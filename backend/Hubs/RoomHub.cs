using Backend.DTOs;
using Backend.Exceptions;
using Backend.Hubs.Clients;
using Backend.Infrastructure;
using Backend.Models;
using Backend.Services.Rooms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Backend.Hubs;

/// <summary>
/// Real-time collaboration on a room's timetables. Mapped at <c>/hubs/room</c>.
/// </summary>
/// <remarks>
/// A connection is in at most one room at a time, and each room is a SignalR group named after
/// the room id. Clients join with <see cref="CreateOrJoinRoom"/>; after that, edits apply to the
/// joined room and every change is broadcast to the group. Expected errors reach the client as
/// <see cref="HubException"/> messages through <see cref="RoomHubExceptionFilter"/>.
/// </remarks>
[Authorize]
public class RoomHub(ILogger<RoomHub> logger, IRoomService roomService) : Hub<IRoomHubClient>
{
    private readonly ILogger<RoomHub> _logger = logger;
    private readonly IRoomService _roomService = roomService;

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        RoomHubLogs.LogUserConnected(_logger, userId, Context.ConnectionId);

        await _roomService.RegisterConnectionAsync(userId, Context.ConnectionId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        try
        {
            var removal = await _roomService.HandleDisconnectAsync(Context.ConnectionId);
            RoomHubLogs.LogUserDisconnected(
                _logger,
                exception,
                removal?.UserId ?? GetUserId(),
                Context.ConnectionId
            );

            if (removal?.RoomId is { } roomId)
                await TrySendMembersAsync(roomId, removal.UserId);
        }
        catch (Exception cleanUpException)
        {
            RoomHubLogs.LogDisconnectCleanUpFailed(_logger, cleanUpException, Context.ConnectionId);
        }
        finally
        {
            await base.OnDisconnectedAsync(exception);
        }
    }

    // === Joining and leaving ===

    /// <summary>
    /// Joins the room (leaving any other room), and returns its members, timetables and visibility.
    /// </summary>
    public async Task<RoomInformation> CreateOrJoinRoom(Guid roomId)
    {
        var userId = GetUserId();
        var move = await _roomService.CreateOrJoinRoomAsync(roomId, userId, Context.ConnectionId);

        if (move.PreviousRoomId is { } previousRoomId && previousRoomId != roomId)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, previousRoomId.ToString());
            await TrySendMembersAsync(previousRoomId);
        }

        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, roomId.ToString());
        }
        catch
        {
            if (move.PreviousRoomId != roomId)
                await _roomService.HandleLeaveRoomAsync(roomId, Context.ConnectionId);
            throw;
        }

        // Access may have been revoked between joining the room and joining its group
        if (!_roomService.IsConnectionInRoom(Context.ConnectionId, roomId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId.ToString());
            throw new HubException("Your access to this room was revoked.");
        }

        RoomHubLogs.LogUserJoinedRoom(_logger, userId, roomId);

        var roomInformation =
            await _roomService.GetRoomInformationAsync(roomId, userId)
            ?? throw new NotFoundException("Room not found.");

        // The caller gets the room from the return value; only the others need telling
        await Clients
            .OthersInGroup(roomId.ToString())
            .ReceiveRoomMembersUpdate(roomInformation.Members);

        return roomInformation;
    }

    public async Task LeaveRoom(Guid roomId)
    {
        var departure = await _roomService.HandleLeaveRoomAsync(roomId, Context.ConnectionId);
        if (departure is null)
            return;

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, roomId.ToString());
        RoomHubLogs.LogUserLeftRoom(_logger, departure.UserId, roomId);

        await TrySendMembersAsync(roomId);
    }

    public async Task<RoomInformation> GetRoomInformation(Guid roomId) =>
        await _roomService.GetRoomInformationAsync(roomId, GetUserId())
        ?? throw new NotFoundException("Room not found.");

    // === Timetables (in the joined room) ===

    public async Task CreateTimetable(CreateTimetableRequest request)
    {
        var roomId = GetCurrentRoomId();

        if (!_roomService.HandleCreateTimetable(roomId, GetUserId(), request))
            throw new NotFoundException("Room not found.");

        await SendTimetablesAsync(roomId);
    }

    /// <returns>False if the timetable is no longer in the room, for example after a delete.</returns>
    public async Task<bool> UpdateTimetable(Guid timetableId, UpdateTimetableRequest request)
    {
        var roomId = GetCurrentRoomId();

        if (!_roomService.HandleUpdateTimetable(roomId, GetUserId(), timetableId, request))
            return false;

        await SendTimetablesAsync(roomId);
        return true;
    }

    public async Task DeleteTimetable(Guid timetableId)
    {
        var roomId = GetCurrentRoomId();

        if (!_roomService.HandleDeleteTimetable(roomId, GetUserId(), timetableId))
        {
            throw new HubException(
                "That timetable can't be deleted here. A room's main timetable can only be deleted from your timetable list."
            );
        }

        await SendTimetablesAsync(roomId);
    }

    /// <summary>Replaces the modules of a timetable in the room with those of another timetable.</summary>
    public async Task CopyTimetableTo(Guid timetableId, Guid timetableIdToCopyTo)
    {
        var roomId = GetCurrentRoomId();

        if (!await _roomService.CopyTimetableToAsync(GetUserId(), roomId, timetableId, timetableIdToCopyTo))
            throw new NotFoundException("Timetable not found.");

        await SendTimetablesAsync(roomId);
    }

    // === Kept times (in the joined room) ===

    public async Task AddKeptTimes(IReadOnlyCollection<KeptTimeRequest> keptTimes)
    {
        var roomId = GetCurrentRoomId();
        var all = await _roomService.AddKeptTimesAsync(roomId, GetUserId(), keptTimes);
        await Clients.Group(roomId.ToString()).ReceiveKeptTimesUpdate(all);
    }

    public async Task RemoveKeptTime(Guid keptTimeId)
    {
        var roomId = GetCurrentRoomId();
        var all = await _roomService.RemoveKeptTimeAsync(roomId, GetUserId(), keptTimeId);
        await Clients.Group(roomId.ToString()).ReceiveKeptTimesUpdate(all);
    }

    // === Members and visibility ===

    public async Task<IReadOnlyCollection<UserSearchResponse>> FindUsersByHandle(
        string handle,
        Guid roomId
    ) => await _roomService.FindUsersByHandleAsync(handle, roomId, GetUserId());

    public async Task SetMemberRole(Guid userId, Guid roomId, RoomRole role)
    {
        await _roomService.SetMemberRoleAsync(roomId, userId, role, GetUserId());
        await SendMembersAsync(roomId);
    }

    public async Task RevokeMemberAccess(Guid userId, Guid roomId)
    {
        var removed = await _roomService.RevokeMemberAccessAsync(roomId, userId, GetUserId());

        await RemoveFromGroupAsync(roomId, removed);
        await TrySendMembersAsync(roomId);
    }

    public async Task UpdateRoomVisibility(Guid roomId, Visibility visibility)
    {
        var removed = await _roomService.UpdateRoomVisibilityAsync(roomId, GetUserId(), visibility);

        await RemoveFromGroupAsync(roomId, removed);
        await Clients.Group(roomId.ToString()).ReceiveRoomVisibilityUpdate(visibility);

        if (removed.Count > 0)
            await TrySendMembersAsync(roomId);
    }

    // === Helpers ===

    private Guid GetUserId() => ClaimsHelper.GetUserId(Context.User!);

    private Guid GetCurrentRoomId() =>
        _roomService.TryGetRoomOfConnection(Context.ConnectionId, out var roomId)
            ? roomId
            : throw new HubException("Join a room first.");

    private async Task RemoveFromGroupAsync(Guid roomId, IReadOnlyCollection<string> connectionIds)
    {
        if (connectionIds.Count == 0)
            return;

        await Clients.Clients(connectionIds).RemovedFromRoom(roomId);
        await Task.WhenAll(
            connectionIds.Select(id => Groups.RemoveFromGroupAsync(id, roomId.ToString()))
        );
    }

    private async Task SendTimetablesAsync(Guid roomId) =>
        await Clients
            .Group(roomId.ToString())
            .ReceiveTimetableUpdate(
                await _roomService.GetTimetablesDetailedInRoomAsync(roomId, GetUserId())
                    ?? throw new NotFoundException("Room not found.")
            );

    private async Task SendMembersAsync(Guid roomId, Guid? requestingUserId = null) =>
        await Clients
            .Group(roomId.ToString())
            .ReceiveRoomMembersUpdate(
                await _roomService.GetRoomMembersAsync(roomId, requestingUserId ?? GetUserId())
                    ?? throw new NotFoundException("Room not found.")
            );

    // The last connection leaving closes the room, after which there is nobody left to notify
    private async Task TrySendMembersAsync(Guid roomId, Guid? requestingUserId = null)
    {
        try
        {
            await SendMembersAsync(roomId, requestingUserId);
        }
        catch (Exception e) when (e is NotFoundException or ForbiddenException) { }
    }
}
