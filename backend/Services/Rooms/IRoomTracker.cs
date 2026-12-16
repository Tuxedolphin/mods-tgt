using Backend.DTOs;
using Backend.Models;

namespace Backend.Services.Rooms;

/// <summary>State used to start tracking a room that was loaded from the database.</summary>
public record RoomInit(
    IReadOnlyCollection<Guid> Editors,
    IReadOnlyCollection<Guid> Viewers,
    IReadOnlyCollection<RoomTimetable> Timetables,
    Visibility Visibility = Visibility.Restricted
);

/// <summary>Result of moving a connection into a room.</summary>
/// <param name="PreviousRoomId">The room the connection was in before, if any.</param>
public record RoomConnectionMove(Guid? PreviousRoomId);

public record RoomConnectionDeparture(Guid UserId);

public record ConnectionRemoval(Guid UserId, Guid? RoomId, bool WasLastConnectionForUser);

/// <summary>What a user may do in a room, worked out from its visibility and their role.</summary>
/// <param name="Role">The user's role, or <c>null</c> if they are not a member.</param>
public record RoomAccess(Visibility Visibility, RoomRole? Role)
{
    public bool CanView => Role is not null || Visibility is Visibility.PublicView or Visibility.PublicEdit;

    public bool CanEdit => Role is RoomRole.Owner or RoomRole.Editor || Visibility == Visibility.PublicEdit;

    public bool CanManageMembers => Role is RoomRole.Owner or RoomRole.Editor;
}

/// <summary>Edits made in a room since its last commit.</summary>
/// <param name="Changed">Created or updated timetables, as they currently are in memory.</param>
/// <param name="Deleted">Ids of timetables deleted from the room.</param>
public record PendingRoomChanges(
    IReadOnlyCollection<RoomTimetable> Changed,
    IReadOnlyCollection<Guid> Deleted
)
{
    public bool IsEmpty => Changed.Count == 0 && Deleted.Count == 0;
}

/// <summary>
/// Thread-safe, in-memory state of open rooms and the hub connections inside them.
/// </summary>
/// <remarks>
/// A room is the main timetable plus every copy made inside it, and shares the main timetable's id.
/// Rooms are loaded when the first user joins and closed once the last user leaves and every
/// pending change is saved. The app runs as a single instance, so this is the source of truth
/// for open rooms.
/// </remarks>
public interface IRoomTracker
{
    /// <summary>Starts tracking an empty room. Returns false if it is already tracked.</summary>
    bool AddRoom(Guid roomId);

    bool RoomExists(Guid roomId);

    /// <summary>Starts tracking a room with the given state. Returns false if it is already tracked.</summary>
    bool SetRoom(Guid roomId, RoomInit init);

    /// <summary>
    /// Stops tracking a room once nobody is in it and nothing is left to save.
    /// Returns false, keeping the room, otherwise.
    /// </summary>
    bool CloseRoom(Guid roomId);

    /// <summary>
    /// Stops tracking a room immediately, dropping unsaved edits. Used when the room itself has
    /// been deleted.
    /// </summary>
    bool DiscardRoom(Guid roomId);

    /// <summary>
    /// Drops a deleted user from every open room: rooms they own are discarded, and elsewhere
    /// their memberships are removed and their timetables lose their owner, as in the database.
    /// </summary>
    void ForgetUser(Guid userId);

    bool RegisterConnection(string connectionId, Guid userId);

    /// <summary>Moves a connection into a room, leaving any room it was in.</summary>
    /// <returns><c>null</c> if the room is not tracked (for example, it has just closed).</returns>
    /// <exception cref="Backend.Exceptions.ForbiddenException">The user may not view the room.</exception>
    RoomConnectionMove? MoveConnectionToRoom(string connectionId, Guid userId, Guid roomId);

    RoomConnectionDeparture? LeaveConnectionFromRoom(string connectionId, Guid roomId);
    ConnectionRemoval? RemoveConnection(string connectionId);
    bool TryGetRoomOfConnection(string connectionId, out Guid roomId);
    bool IsConnectionInRoom(string connectionId, Guid roomId);

    /// <summary>Gets the distinct users with at least one connection in the room.</summary>
    bool TryGetUsersInRoom(Guid roomId, out IReadOnlyCollection<Guid> users);

    /// <summary>Gets a consistent snapshot of what the user may do in the room.</summary>
    bool TryGetAccess(Guid roomId, Guid userId, out RoomAccess access);

    bool SetMemberRole(Guid roomId, Guid userId, RoomRole role);

    /// <summary>Removes a member's role and takes their connections out of the room.</summary>
    /// <returns>The connections that were removed.</returns>
    IReadOnlyCollection<string> RemoveMemberRoleAndConnections(Guid roomId, Guid userId);

    bool TryGetEditorsInRoom(Guid roomId, out IReadOnlyCollection<Guid> editors);
    bool TryGetViewersInRoom(Guid roomId, out IReadOnlyCollection<Guid> viewers);
    bool TryGetVisibilityOfRoom(Guid roomId, out Visibility visibility);

    /// <summary>
    /// Changes a room's visibility and takes out connections of users who can no longer view it.
    /// </summary>
    bool UpdateRoomVisibility(
        Guid roomId,
        Visibility visibility,
        out IReadOnlyCollection<string> removedConnectionIds
    );

    bool TryGetTimetablesInRoom(Guid roomId, out IReadOnlyCollection<RoomTimetable> timetables);
    RoomTimetable? GetTimetableById(Guid roomId, Guid timetableId);

    /// <summary>Stores a new or edited timetable and marks it for the next commit.</summary>
    /// <returns>False if the room is not tracked or the timetable was deleted from it.</returns>
    bool AddOrUpdateTimetable(RoomTimetable timetable);

    /// <summary>
    /// Replaces a timetable that is still in the room and marks it changed. Unlike
    /// <see cref="AddOrUpdateTimetable"/> it never brings back one that was deleted.
    /// </summary>
    bool UpdateTimetable(RoomTimetable timetable);

    /// <summary>Removes a timetable from the room and marks it for deletion on the next commit.</summary>
    /// <returns>False if the timetable is not in this room.</returns>
    bool DeleteTimetable(Guid roomId, Guid timetableId);

    /// <summary>
    /// Serialises commits of one room, so an older snapshot can never be saved over a newer one.
    /// </summary>
    /// <returns>A handle that releases the lock, or <c>null</c> if the room is not tracked.</returns>
    Task<IDisposable?> AcquireCommitLockAsync(Guid roomId);

    /// <summary>Takes the room's unsaved edits, leaving nothing pending.</summary>
    /// <returns><c>null</c> if the room is not tracked.</returns>
    PendingRoomChanges? TakePendingChanges(Guid roomId);

    /// <summary>Puts back edits taken by a commit that failed, so the next commit retries them.</summary>
    void RestorePendingChanges(Guid roomId, PendingRoomChanges changes);
}
