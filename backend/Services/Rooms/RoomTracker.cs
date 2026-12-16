using System.Collections.Concurrent;
using Backend.DTOs;
using Backend.Exceptions;
using Backend.Infrastructure;
using Backend.Models;

namespace Backend.Services.Rooms;

/// <summary>
/// In-memory state of every open room and every hub connection. Registered as a singleton.
/// </summary>
/// <remarks>
/// Each room's state is guarded by locking its <see cref="RoomState"/> instance. Rooms are
/// replaced rather than reused, so after taking the lock callers check the instance is still
/// the tracked one. Edits stay in memory until <see cref="TakePendingChanges"/> hands them to a
/// commit; a failed commit gives them back through <see cref="RestorePendingChanges"/>.
/// </remarks>
public class RoomTracker : IRoomTracker
{
    private record ConnectionSession(Guid UserId, Guid? RoomId);

    private sealed class RoomState
    {
        public ConcurrentHashSet<Guid> Editors { get; init; } = [];
        public ConcurrentHashSet<Guid> Viewers { get; init; } = [];
        public ConcurrentDictionary<Guid, RoomTimetable> Timetables { get; init; } = new();
        public Visibility Visibility { get; set; } = Visibility.Restricted;

        public HashSet<Guid> Changed { get; } = [];
        public HashSet<Guid> Deleted { get; } = [];
        public SemaphoreSlim CommitLock { get; } = new(1, 1);
    }

    private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
    {
        public void Dispose() => semaphore.Release();
    }

    private readonly ConcurrentDictionary<string, ConnectionSession> _connections = new();
    private readonly ConcurrentDictionary<Guid, RoomState> _rooms = new();

    public bool AddRoom(Guid roomId) => _rooms.TryAdd(roomId, new RoomState());

    public bool RoomExists(Guid roomId) => _rooms.ContainsKey(roomId);

    public bool SetRoom(Guid roomId, RoomInit init)
    {
        var invalidTimetable = init.Timetables.FirstOrDefault(t => t.RoomId != roomId);
        if (invalidTimetable is not null)
        {
            throw new ArgumentException(
                $"Timetable {invalidTimetable.Id} does not belong to room {roomId}.",
                nameof(init)
            );
        }

        var roomState = new RoomState
        {
            Editors = [.. init.Editors],
            Viewers = [.. init.Viewers],
            Timetables = new ConcurrentDictionary<Guid, RoomTimetable>(
                init.Timetables.ToDictionary(t => t.Id, t => t)
            ),
            Visibility = init.Visibility,
        };

        return _rooms.TryAdd(roomId, roomState);
    }

    public bool CloseRoom(Guid roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            if (HasConnectionsInRoom(roomId) || roomState.Changed.Count > 0 || roomState.Deleted.Count > 0)
                return false;

            return _rooms.TryRemove(new KeyValuePair<Guid, RoomState>(roomId, roomState));
        }
    }

    public bool DiscardRoom(Guid roomId) => _rooms.TryRemove(roomId, out _);

    public void ForgetUser(Guid userId)
    {
        foreach (var (roomId, roomState) in _rooms)
        {
            lock (roomState)
            {
                if (roomState.Timetables.GetValueOrDefault(roomId)?.UserId == userId)
                {
                    _rooms.TryRemove(new KeyValuePair<Guid, RoomState>(roomId, roomState));
                    continue;
                }

                roomState.Editors.Remove(userId);
                roomState.Viewers.Remove(userId);

                // The database keeps their copies with no owner, so match it and keep any
                // unsaved edits others made to them
                foreach (var timetable in roomState.Timetables.Values.Where(t => t.UserId == userId))
                    roomState.Timetables[timetable.Id] = timetable with { UserId = null };
            }
        }
    }

    // === Connections ===

    public bool RegisterConnection(string connectionId, Guid userId) =>
        _connections.TryAdd(connectionId, new ConnectionSession(userId, null));

    public RoomConnectionMove? MoveConnectionToRoom(string connectionId, Guid userId, Guid roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return null;

        lock (roomState)
        {
            if (!IsCurrent(roomId, roomState))
                return null;

            if (!AccessOf(roomId, roomState, userId).CanView)
                throw new ForbiddenException("You do not have permission to view this room.");

            while (_connections.TryGetValue(connectionId, out var currentConnection))
            {
                if (currentConnection.UserId != userId)
                {
                    throw new InvalidOperationException(
                        $"Connection {connectionId} does not belong to user {userId}."
                    );
                }

                if (currentConnection.RoomId == roomId)
                    return new RoomConnectionMove(roomId);

                var updatedConnection = currentConnection with { RoomId = roomId };
                if (_connections.TryUpdate(connectionId, updatedConnection, currentConnection))
                    return new RoomConnectionMove(currentConnection.RoomId);
            }

            throw new InvalidOperationException($"Connection {connectionId} is not registered.");
        }
    }

    public RoomConnectionDeparture? LeaveConnectionFromRoom(string connectionId, Guid roomId)
    {
        if (!_connections.TryGetValue(connectionId, out var initialConnection))
            return null;

        if (initialConnection.RoomId != roomId)
            return null;

        if (!_rooms.TryGetValue(roomId, out var roomState))
            return DetachConnection(connectionId, roomId);

        lock (roomState)
        {
            return DetachConnection(connectionId, roomId);
        }
    }

    public ConnectionRemoval? RemoveConnection(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out var removedConnection))
            return null;

        return new ConnectionRemoval(
            removedConnection.UserId,
            removedConnection.RoomId,
            !_connections.Values.Any(connection => connection.UserId == removedConnection.UserId)
        );
    }

    public bool TryGetRoomOfConnection(string connectionId, out Guid roomId)
    {
        if (
            _connections.TryGetValue(connectionId, out var connection)
            && connection.RoomId is { } currentRoomId
        )
        {
            roomId = currentRoomId;
            return true;
        }

        roomId = default;
        return false;
    }

    public bool IsConnectionInRoom(string connectionId, Guid roomId) =>
        _connections.TryGetValue(connectionId, out var connection) && connection.RoomId == roomId;

    public bool TryGetUsersInRoom(Guid roomId, out IReadOnlyCollection<Guid> users)
    {
        if (!_rooms.ContainsKey(roomId))
        {
            users = [];
            return false;
        }

        users =
        [
            .. _connections
                .Values.Where(connection => connection.RoomId == roomId)
                .Select(connection => connection.UserId)
                .Distinct(),
        ];

        return true;
    }

    // === Members and access ===

    public bool TryGetAccess(Guid roomId, Guid userId, out RoomAccess access)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
        {
            access = new RoomAccess(Visibility.Restricted, null);
            return false;
        }

        lock (roomState)
        {
            access = AccessOf(roomId, roomState, userId);
            return true;
        }
    }

    public bool SetMemberRole(Guid roomId, Guid userId, RoomRole role)
    {
        if (role is not RoomRole.Editor and not RoomRole.Viewer)
        {
            throw new ArgumentOutOfRangeException(
                nameof(role),
                role,
                "Members must be editors or viewers."
            );
        }

        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            if (!IsCurrent(roomId, roomState))
                return false;

            roomState.Editors.Remove(userId);
            roomState.Viewers.Remove(userId);

            if (role == RoomRole.Editor)
                roomState.Editors.Add(userId);
            else
                roomState.Viewers.Add(userId);

            return true;
        }
    }

    public IReadOnlyCollection<string> RemoveMemberRoleAndConnections(Guid roomId, Guid userId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return [];

        lock (roomState)
        {
            roomState.Editors.Remove(userId);
            roomState.Viewers.Remove(userId);

            return DetachConnectionsWhere(roomId, connection => connection.UserId == userId);
        }
    }

    public bool TryGetEditorsInRoom(Guid roomId, out IReadOnlyCollection<Guid> editors)
    {
        var found = _rooms.TryGetValue(roomId, out var roomState);
        editors = found ? roomState!.Editors.ToArray() : [];

        return found;
    }

    public bool TryGetViewersInRoom(Guid roomId, out IReadOnlyCollection<Guid> viewers)
    {
        var found = _rooms.TryGetValue(roomId, out var roomState);
        viewers = found ? roomState!.Viewers.ToArray() : [];

        return found;
    }

    public bool TryGetVisibilityOfRoom(Guid roomId, out Visibility visibility)
    {
        var found = _rooms.TryGetValue(roomId, out var roomState);
        visibility = found ? roomState!.Visibility : Visibility.Restricted;

        return found;
    }

    public bool UpdateRoomVisibility(
        Guid roomId,
        Visibility visibility,
        out IReadOnlyCollection<string> removedConnectionIds
    )
    {
        if (!Enum.IsDefined(visibility))
        {
            throw new ArgumentOutOfRangeException(
                nameof(visibility),
                visibility,
                "The room visibility is invalid."
            );
        }

        removedConnectionIds = [];
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            if (!IsCurrent(roomId, roomState))
                return false;

            roomState.Visibility = visibility;
            removedConnectionIds = DetachConnectionsWhere(
                roomId,
                connection => !AccessOf(roomId, roomState, connection.UserId).CanView
            );
            return true;
        }
    }

    // === Timetables ===

    public bool TryGetTimetablesInRoom(
        Guid roomId,
        out IReadOnlyCollection<RoomTimetable> timetables
    )
    {
        var found = _rooms.TryGetValue(roomId, out var roomState);
        timetables = found ? [.. roomState!.Timetables.Values] : [];

        return found;
    }

    public RoomTimetable? GetTimetableById(Guid roomId, Guid timetableId) =>
        _rooms.TryGetValue(roomId, out var roomState)
            ? roomState.Timetables.GetValueOrDefault(timetableId)
            : null;

    public bool AddOrUpdateTimetable(RoomTimetable timetable)
    {
        var roomId = timetable.RoomId;
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            // A stale client can still send updates for a timetable someone else just deleted
            if (!IsCurrent(roomId, roomState) || roomState.Deleted.Contains(timetable.Id))
                return false;

            roomState.Timetables[timetable.Id] = timetable;
            roomState.Changed.Add(timetable.Id);
            return true;
        }
    }

    public bool UpdateTimetable(RoomTimetable timetable)
    {
        var roomId = timetable.RoomId;
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            // The caller read the timetable outside this lock, so it may have been deleted since
            if (!IsCurrent(roomId, roomState) || !roomState.Timetables.ContainsKey(timetable.Id))
                return false;

            roomState.Timetables[timetable.Id] = timetable;
            roomState.Changed.Add(timetable.Id);
            return true;
        }
    }

    public bool DeleteTimetable(Guid roomId, Guid timetableId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return false;

        lock (roomState)
        {
            if (!IsCurrent(roomId, roomState) || !roomState.Timetables.TryRemove(timetableId, out _))
                return false;

            roomState.Changed.Remove(timetableId);
            roomState.Deleted.Add(timetableId);
            return true;
        }
    }

    // === Commits ===

    public async Task<IDisposable?> AcquireCommitLockAsync(Guid roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return null;

        await roomState.CommitLock.WaitAsync();
        return new Releaser(roomState.CommitLock);
    }

    public PendingRoomChanges? TakePendingChanges(Guid roomId)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return null;

        lock (roomState)
        {
            var changes = new PendingRoomChanges(
                [
                    .. roomState
                        .Changed.Select(id => roomState.Timetables.GetValueOrDefault(id))
                        .OfType<RoomTimetable>(),
                ],
                [.. roomState.Deleted]
            );

            roomState.Changed.Clear();
            roomState.Deleted.Clear();
            return changes;
        }
    }

    public void RestorePendingChanges(Guid roomId, PendingRoomChanges changes)
    {
        if (!_rooms.TryGetValue(roomId, out var roomState))
            return;

        lock (roomState)
        {
            foreach (var timetable in changes.Changed)
            {
                if (roomState.Timetables.ContainsKey(timetable.Id))
                    roomState.Changed.Add(timetable.Id);
            }

            roomState.Deleted.UnionWith(changes.Deleted);
        }
    }

    // === Helpers ===

    private bool IsCurrent(Guid roomId, RoomState roomState) =>
        _rooms.TryGetValue(roomId, out var current) && ReferenceEquals(roomState, current);

    private bool HasConnectionsInRoom(Guid roomId) =>
        _connections.Values.Any(connection => connection.RoomId == roomId);

    private static RoomAccess AccessOf(Guid roomId, RoomState roomState, Guid userId)
    {
        RoomRole? role =
            roomState.Timetables.GetValueOrDefault(roomId)?.UserId == userId ? RoomRole.Owner
            : roomState.Editors.Contains(userId) ? RoomRole.Editor
            : roomState.Viewers.Contains(userId) ? RoomRole.Viewer
            : null;

        return new RoomAccess(roomState.Visibility, role);
    }

    private RoomConnectionDeparture? DetachConnection(string connectionId, Guid roomId)
    {
        while (_connections.TryGetValue(connectionId, out var currentConnection))
        {
            if (currentConnection.RoomId != roomId)
                return null;

            var updatedConnection = currentConnection with { RoomId = null };
            if (_connections.TryUpdate(connectionId, updatedConnection, currentConnection))
                return new RoomConnectionDeparture(currentConnection.UserId);
        }

        return null;
    }

    private List<string> DetachConnectionsWhere(
        Guid roomId,
        Func<ConnectionSession, bool> shouldDetach
    )
    {
        var detached = new List<string>();
        foreach (var (connectionId, connection) in _connections)
        {
            if (connection.RoomId != roomId || !shouldDetach(connection))
                continue;

            if (DetachConnection(connectionId, roomId) is not null)
                detached.Add(connectionId);
        }

        return detached;
    }
}
