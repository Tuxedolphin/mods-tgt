using System.Data.Common;
using Backend.Data;
using Backend.DTOs;
using Backend.DTOs.Mappings;
using Backend.Exceptions;
using Backend.Models;
using Backend.Services.Profiles;
using Backend.Services.Timetables;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services.Rooms;

public class RoomService(
    ILogger<RoomService> logger,
    IRoomTracker roomTracker,
    ITimetableService timetableService,
    IProfileResponseMapper profileResponseMapper,
    AppDbContext context
) : IRoomService
{
    // Edits can arrive while an empty room is being closed; after this many rounds the room
    // stays open and the next departure tries again
    private const int MaxCloseAttempts = 3;

    private readonly ILogger<RoomService> _logger = logger;
    private readonly IRoomTracker _roomTracker = roomTracker;
    private readonly ITimetableService _timetableService = timetableService;
    private readonly IProfileResponseMapper _profileResponseMapper = profileResponseMapper;
    private readonly AppDbContext _context = context;

    public bool RoomExists(Guid roomId) => _roomTracker.RoomExists(roomId);

    // === Connections ===

    public async Task RegisterConnectionAsync(Guid userId, string connectionId)
    {
        if (!await _context.Profiles.AnyAsync(p => p.Id == userId))
            throw new NotFoundException("User not found.");

        if (!_roomTracker.RegisterConnection(connectionId, userId))
        {
            throw new InvalidOperationException(
                $"Connection {connectionId} is already registered."
            );
        }
    }

    public async Task<RoomConnectionMove> CreateOrJoinRoomAsync(
        Guid roomId,
        Guid userId,
        string connectionId
    )
    {
        // The room can close between loading it and joining it, so load it again once
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (!_roomTracker.RoomExists(roomId))
                await LoadRoomIntoTrackerAsync(roomId);

            RoomConnectionMove? move;
            try
            {
                move = _roomTracker.MoveConnectionToRoom(connectionId, userId, roomId);
            }
            catch (ForbiddenException)
            {
                await FinaliseRoomDepartureAsync(roomId);
                throw;
            }

            if (move is null)
                continue;

            if (move.PreviousRoomId is { } previousRoomId && previousRoomId != roomId)
                await FinaliseRoomDepartureAsync(previousRoomId);

            return move;
        }

        throw new InvalidOperationException($"Room {roomId} closed repeatedly while joining.");
    }

    public async Task<RoomConnectionDeparture?> HandleLeaveRoomAsync(
        Guid roomId,
        string connectionId
    )
    {
        var departure = _roomTracker.LeaveConnectionFromRoom(connectionId, roomId);
        if (departure is null)
            return null;

        await FinaliseRoomDepartureAsync(roomId);
        return departure;
    }

    public async Task<ConnectionRemoval?> HandleDisconnectAsync(string connectionId)
    {
        var removal = _roomTracker.RemoveConnection(connectionId);

        if (removal?.RoomId is { } roomId)
            await FinaliseRoomDepartureAsync(roomId);

        return removal;
    }

    public bool TryGetRoomOfConnection(string connectionId, out Guid roomId) =>
        _roomTracker.TryGetRoomOfConnection(connectionId, out roomId);

    public bool IsConnectionInRoom(string connectionId, Guid roomId) =>
        _roomTracker.IsConnectionInRoom(connectionId, roomId);

    // === Room information ===

    public async Task<RoomInformation?> GetRoomInformationAsync(Guid roomId, Guid userId)
    {
        var members = await GetRoomMembersAsync(roomId, userId);
        var timetables = await GetTimetablesDetailedInRoomAsync(roomId, userId);

        if (
            members is null
            || timetables is null
            || !_roomTracker.TryGetVisibilityOfRoom(roomId, out var visibility)
        )
        {
            return null;
        }

        return new RoomInformation(
            roomId,
            members,
            timetables,
            visibility,
            await GetKeptTimesAsync(roomId)
        );
    }

    public async Task<IReadOnlyCollection<RoomMemberResponse>?> GetRoomMembersAsync(
        Guid roomId,
        Guid userId
    )
    {
        if (!_roomTracker.TryGetUsersInRoom(roomId, out var usersInRoom))
            return null;

        RequireAccess(roomId, userId, a => a.CanView, "view this room");

        var ownerId =
            _roomTracker.GetTimetableById(roomId, roomId)?.UserId
            ?? throw new InvalidOperationException($"Room {roomId} has no main timetable.");

        var roles = await _context
            .RoomMembers.Where(member => member.RoomId == roomId)
            .ToDictionaryAsync(member => member.UserId, member => member.Role);
        roles[ownerId] = RoomRole.Owner;

        var memberIds = roles.Keys.ToList();
        var online = usersInRoom.ToHashSet();

        var profilesById = await _context
            .Profiles.AsNoTracking()
            .Where(profile => memberIds.Contains(profile.Id))
            .ToDictionaryAsync(p => p.Id);

        return
        [
            .. roles
                // Accounts that haven't finished onboarding have no name to show yet
                .Where(member =>
                    profilesById.TryGetValue(member.Key, out var profile)
                    && profile.Username is not null
                    && profile.Handle is not null
                )
                .Select(member =>
                    _profileResponseMapper.ToRoomMemberResponse(
                        profilesById[member.Key],
                        member.Value,
                        online.Contains(member.Key)
                    )
                )
                .OrderBy(member => member.Role)
                .ThenBy(member => member.Handle),
        ];
    }

    public async Task<IReadOnlyCollection<TimetableDetailedResponse>?> GetTimetablesDetailedInRoomAsync(
        Guid roomId,
        Guid userId
    )
    {
        if (!_roomTracker.TryGetTimetablesInRoom(roomId, out _))
            return null;

        RequireAccess(roomId, userId, a => a.CanView, "view this room");

        return await GetOpenRoomTimetablesAsync(roomId);
    }

    public async Task<IReadOnlyCollection<TimetableDetailedResponse>?> GetOpenRoomTimetablesAsync(
        Guid roomId
    )
    {
        if (!_roomTracker.TryGetTimetablesInRoom(roomId, out var timetables))
            return null;

        var ownerIds = timetables.Select(t => t.UserId).ToHashSet();
        var profilesById = await _context
            .Profiles.AsNoTracking()
            .Where(p => ownerIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        // The frontend treats the first timetable as the room's main one
        return
        [
            .. timetables
                .OrderBy(t => t.Id != roomId)
                .ThenBy(t => t.CreatedAt)
                .Select(t =>
                    t.ToDetailedResponse(
                        t.UserId is { } ownerId && profilesById.TryGetValue(ownerId, out var profile)
                            ? _profileResponseMapper.ToResponse(profile)
                            : ProfileResponse.DeletedUser
                    )
                ),
        ];
    }

    public async Task<IReadOnlyCollection<UserSearchResponse>> FindUsersByHandleAsync(
        string handle,
        Guid roomId,
        Guid callerId
    )
    {
        const int maxResults = 10;

        var prefix = ProfileHandleValidator.Normalize(handle);
        if (prefix.Length < 2)
            return [];

        RequireAccess(roomId, callerId, a => a.CanView, "view this room");
        _roomTracker.TryGetUsersInRoom(roomId, out var usersInRoom);

        var existingMemberIds = await _context
            .RoomMembers.Where(member => member.RoomId == roomId)
            .Select(member => member.UserId)
            .ToListAsync();

        var profiles = await _context
            .Profiles.AsNoTracking()
            .Where(u => u.Username != null && u.Handle != null)
            .Where(u => u.Handle!.StartsWith(prefix))
            .Where(u => !usersInRoom.Contains(u.Id))
            .Where(u => !existingMemberIds.Contains(u.Id))
            .Where(u => u.Id != callerId)
            .OrderBy(u => u.Handle)
            .Take(maxResults)
            .ToListAsync();

        return profiles.ConvertAll(_profileResponseMapper.ToUserSearchResponse);
    }

    // === Timetables ===

    public bool HandleCreateTimetable(
        Guid roomId,
        Guid userId,
        CreateTimetableRequest request
    )
    {
        if (!_roomTracker.RoomExists(roomId))
            return false;

        RequireAccess(roomId, userId, a => a.CanEdit, "edit this room");

        return _roomTracker.AddOrUpdateTimetable(
            new RoomTimetable
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Name = request.Name,
                Semester = request.Semester,
                AcademicYear = request.AcademicYear,
                MetaData = [.. request.MetaData],
                RoomId = roomId,
                CreatedAt = DateTime.UtcNow,
            }
        );
    }

    public bool HandleUpdateTimetable(
        Guid roomId,
        Guid userId,
        Guid timetableId,
        UpdateTimetableRequest request
    )
    {
        RequireAccess(roomId, userId, a => a.CanEdit, "edit this room");

        return _roomTracker.GetTimetableById(roomId, timetableId) is { } timetable
            && _roomTracker.UpdateTimetable(timetable.ApplyUpdate(request));
    }

    public bool HandleDeleteTimetable(Guid roomId, Guid userId, Guid timetableId)
    {
        // The main timetable can only go together with its room, through DELETE /timetable/{id}
        if (roomId == timetableId)
            return false;

        RequireAccess(roomId, userId, a => a.CanEdit, "edit this room");

        return _roomTracker.DeleteTimetable(roomId, timetableId);
    }

    public async Task<bool> CopyTimetableToAsync(
        Guid userId,
        Guid roomId,
        Guid sourceId,
        Guid targetId
    )
    {
        // The source must be visible to the caller: either in this room or one of their own
        var modules =
            _roomTracker.GetTimetableById(roomId, sourceId)?.MetaData
            ?? (await _timetableService.GetTimetableByIdAsync(sourceId, userId)).MetaData;

        var target = _roomTracker.GetTimetableById(roomId, targetId);
        if (target is null)
            return false;

        return HandleUpdateTimetable(
            roomId,
            userId,
            targetId,
            new UpdateTimetableRequest { Name = target.Name, MetaData = [.. modules] }
        );
    }

    // === Kept times ===

    public async Task<IReadOnlyCollection<KeptTimeResponse>> AddKeptTimesAsync(
        Guid roomId,
        Guid userId,
        IReadOnlyCollection<KeptTimeRequest> requests
    )
    {
        RequireAccess(roomId, userId, a => a.CanEdit, "edit this room");

        // Two people, or a double click, can ask for the same time
        var existing = await GetKeptTimesAsync(roomId);
        var added = requests
            .Select(r => r with { Label = r.Label.Trim() })
            .Distinct()
            .Where(r =>
                !existing.Any(k =>
                    (k.Kind, k.Label, k.Day, k.Start, k.End) == (r.Kind, r.Label, r.Day, r.Start, r.End)
                )
            )
            .ToList();
        if (existing.Count + added.Count > KeptTime.MaxPerRoom)
            throw new BadRequestException($"A room can keep at most {KeptTime.MaxPerRoom} times free.");

        _context.KeptTimes.AddRange(
            added.Select(r => new KeptTime
            {
                Id = Guid.NewGuid(),
                RoomId = roomId,
                Kind = r.Kind,
                Label = r.Label,
                Day = r.Day,
                Start = r.Start,
                End = r.End,
            })
        );
        await _context.SaveChangesAsync();
        return await GetKeptTimesAsync(roomId);
    }

    public async Task<IReadOnlyCollection<KeptTimeResponse>> RemoveKeptTimeAsync(
        Guid roomId,
        Guid userId,
        Guid keptTimeId
    )
    {
        RequireAccess(roomId, userId, a => a.CanEdit, "edit this room");

        await _context
            .KeptTimes.Where(k => k.Id == keptTimeId && k.RoomId == roomId)
            .ExecuteDeleteAsync();
        return await GetKeptTimesAsync(roomId);
    }

    private async Task<IReadOnlyCollection<KeptTimeResponse>> GetKeptTimesAsync(Guid roomId)
    {
        var keptTimes = await _context
            .KeptTimes.AsNoTracking()
            .Where(k => k.RoomId == roomId)
            .ToListAsync();
        return
        [
            .. keptTimes
                .OrderBy(k => k.Day)
                .ThenBy(k => k.Start)
                .Select(k => new KeptTimeResponse(k.Id, k.Kind, k.Label, k.Day, k.Start, k.End)),
        ];
    }

    // === Members ===

    public async Task<IReadOnlyCollection<string>> UpdateRoomVisibilityAsync(
        Guid roomId,
        Guid callerId,
        Visibility visibility
    )
    {
        if (!Enum.IsDefined(visibility))
            throw new BadRequestException("The room visibility is invalid.");

        RequireAccess(roomId, callerId, a => a.Role == RoomRole.Owner, "change the room's visibility");

        var room =
            await _context.Rooms.FindAsync(roomId)
            ?? throw new NotFoundException("Room not found.");

        room.Visibility = visibility;
        await _context.SaveChangesAsync();

        if (!_roomTracker.UpdateRoomVisibility(roomId, visibility, out var removedConnectionIds))
            throw new NotFoundException("Room not found.");

        if (removedConnectionIds.Count > 0)
            await FinaliseRoomDepartureAsync(roomId);

        return removedConnectionIds;
    }

    public async Task SetMemberRoleAsync(Guid roomId, Guid userId, RoomRole role, Guid callerId)
    {
        if (role is not RoomRole.Editor and not RoomRole.Viewer)
            throw new BadRequestException("Members must be editors or viewers.");

        RequireAccess(roomId, callerId, a => a.CanManageMembers, "change members' roles");

        if (userId == callerId && role == RoomRole.Editor)
            throw new ForbiddenException("You cannot make yourself an editor.");

        if (IsOwner(roomId, userId))
            throw new BadRequestException("The room owner's role cannot be changed.");

        var membership = await _context.RoomMembers.SingleOrDefaultAsync(member =>
            member.RoomId == roomId && member.UserId == userId
        );

        if (membership?.Role == role)
            return;

        if (membership is null)
        {
            if (!await _context.Profiles.AnyAsync(profile => profile.Id == userId))
                throw new NotFoundException("User not found.");

            _context.RoomMembers.Add(
                new RoomMember
                {
                    RoomId = roomId,
                    UserId = userId,
                    Role = role,
                }
            );
        }
        else
        {
            membership.Role = role;
        }

        await _context.SaveChangesAsync();

        if (!_roomTracker.SetMemberRole(roomId, userId, role))
            throw new NotFoundException("Room not found.");
    }

    public async Task<IReadOnlyCollection<string>> RevokeMemberAccessAsync(
        Guid roomId,
        Guid userId,
        Guid callerId
    )
    {
        RequireAccess(roomId, callerId, a => a.CanManageMembers, "remove members");

        if (userId == callerId)
            throw new BadRequestException("Leave the room to remove your own access.");

        if (IsOwner(roomId, userId))
            throw new BadRequestException("The room owner's access cannot be revoked.");

        await _context
            .RoomMembers.Where(member => member.RoomId == roomId && member.UserId == userId)
            .ExecuteDeleteAsync();

        var removedConnections = _roomTracker.RemoveMemberRoleAndConnections(roomId, userId);
        if (removedConnections.Count > 0)
            await FinaliseRoomDepartureAsync(roomId);

        return removedConnections;
    }

    // === Saving and closing ===

    public async Task<bool> CommitChangesAsync(Guid roomId)
    {
        using var commitLock = await _roomTracker.AcquireCommitLockAsync(roomId);
        if (commitLock is null)
            return true;

        var changes = _roomTracker.TakePendingChanges(roomId);
        if (changes is null || changes.IsEmpty)
            return true;

        try
        {
            await _timetableService.SaveRoomChangesAsync(roomId, changes);
            return true;
        }
        catch (Exception e) when (e is DbException or DbUpdateException or InvalidOperationException)
        {
            _context.ChangeTracker.Clear();
            _roomTracker.RestorePendingChanges(roomId, changes);
            RoomServiceLogs.LogCommitFailed(_logger, e, roomId);
            return false;
        }
    }

    private async Task FinaliseRoomDepartureAsync(Guid roomId)
    {
        for (var attempt = 0; attempt < MaxCloseAttempts; attempt++)
        {
            if (!await CommitChangesAsync(roomId))
                return;

            if (!_roomTracker.TryGetUsersInRoom(roomId, out var users) || users.Count > 0)
                return;

            // Refused when an edit slipped in after the commit, so commit again
            if (_roomTracker.CloseRoom(roomId))
                return;
        }
    }

    private async Task LoadRoomIntoTrackerAsync(Guid roomId)
    {
        var room =
            await _context.Rooms.AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId)
            ?? throw new NotFoundException("Room not found.");

        var timetables = await _context
            .Timetables.AsNoTracking()
            .Where(t => t.RoomId == roomId)
            .ToListAsync();

        var members = await _context
            .RoomMembers.AsNoTracking()
            .Where(m => m.RoomId == roomId)
            .ToListAsync();

        _roomTracker.SetRoom(
            roomId,
            new RoomInit(
                [.. members.Where(m => m.Role == RoomRole.Editor).Select(m => m.UserId)],
                [.. members.Where(m => m.Role == RoomRole.Viewer).Select(m => m.UserId)],
                [.. timetables.Select(t => t.ToRoomTimetable())],
                room.Visibility
            )
        );
    }

    // === Access ===

    private void RequireAccess(
        Guid roomId,
        Guid userId,
        Func<RoomAccess, bool> isAllowed,
        string action
    )
    {
        if (!_roomTracker.TryGetAccess(roomId, userId, out var access))
            throw new NotFoundException("Room not found.");

        if (!isAllowed(access))
            throw new ForbiddenException($"You do not have permission to {action}.");
    }

    private bool IsOwner(Guid roomId, Guid userId) =>
        _roomTracker.GetTimetableById(roomId, roomId)?.UserId == userId;
}
