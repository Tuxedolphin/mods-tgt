using Backend.DTOs;
using Backend.Models;

namespace Backend.Services.Rooms;

/// <summary>
/// Collaborative editing of a room's timetables over the room hub.
/// </summary>
/// <remarks>
/// Edits are applied to <see cref="IRoomTracker"/> and broadcast straight away, then saved to the
/// database whenever someone leaves the room. Permission failures throw
/// <see cref="Backend.Exceptions.ForbiddenException"/>; an unknown or closed room throws
/// <see cref="Backend.Exceptions.NotFoundException"/>.
/// </remarks>
public interface IRoomService
{
    bool RoomExists(Guid roomId);

    /// <summary>Registers a new hub connection for a user with a profile.</summary>
    Task RegisterConnectionAsync(Guid userId, string connectionId);

    /// <summary>
    /// Moves the connection into the room, loading the room from the database if nobody has it
    /// open. Leaving the previous room saves its changes.
    /// </summary>
    Task<RoomConnectionMove> CreateOrJoinRoomAsync(Guid roomId, Guid userId, string connectionId);

    /// <summary>Takes the connection out of the room, then saves and possibly closes it.</summary>
    /// <returns><c>null</c> if the connection was not in that room.</returns>
    Task<RoomConnectionDeparture?> HandleLeaveRoomAsync(Guid roomId, string connectionId);

    /// <summary>Forgets a closed connection, saving and possibly closing the room it was in.</summary>
    Task<ConnectionRemoval?> HandleDisconnectAsync(string connectionId);

    bool TryGetRoomOfConnection(string connectionId, out Guid roomId);
    bool IsConnectionInRoom(string connectionId, Guid roomId);

    Task<RoomInformation?> GetRoomInformationAsync(Guid roomId, Guid userId);
    Task<IReadOnlyCollection<RoomMemberResponse>?> GetRoomMembersAsync(Guid roomId, Guid userId);

    /// <summary>Gets the room's timetables, with the main timetable first.</summary>
    Task<IReadOnlyCollection<TimetableDetailedResponse>?> GetTimetablesDetailedInRoomAsync(
        Guid roomId,
        Guid userId
    );

    /// <summary>
    /// Gets an open room's timetables without an access check, for updates the server sends
    /// to the room itself. Returns null if the room is not open.
    /// </summary>
    Task<IReadOnlyCollection<TimetableDetailedResponse>?> GetOpenRoomTimetablesAsync(Guid roomId);

    /// <summary>Finds users by handle prefix who could be added to the room.</summary>
    Task<IReadOnlyCollection<UserSearchResponse>> FindUsersByHandleAsync(
        string handle,
        Guid roomId,
        Guid callerId
    );

    /// <summary>Adds a new timetable, owned by the caller, to the room.</summary>
    /// <returns>False if the room is not open.</returns>
    bool HandleCreateTimetable(
        Guid roomId,
        Guid userId,
        CreateTimetableRequest request
    );

    /// <summary>Changes the name and modules of a timetable in the room.</summary>
    /// <returns>False if the timetable is not in the room.</returns>
    bool HandleUpdateTimetable(
        Guid roomId,
        Guid userId,
        Guid timetableId,
        UpdateTimetableRequest request
    );

    /// <summary>Deletes a timetable that was added to the room.</summary>
    /// <returns>False for the main timetable, or a timetable that is not in the room.</returns>
    bool HandleDeleteTimetable(Guid roomId, Guid userId, Guid timetableId);

    /// <summary>
    /// Replaces the modules of a timetable in the room with those of another timetable, which
    /// must be in the same room or owned by the caller.
    /// </summary>
    /// <returns>False if the target is not in the room.</returns>
    Task<bool> CopyTimetableToAsync(Guid userId, Guid roomId, Guid sourceId, Guid targetId);

    /// <summary>Adds times the room keeps free. Anyone who can edit may do this.</summary>
    /// <returns>All of the room's kept times.</returns>
    Task<IReadOnlyCollection<KeptTimeResponse>> AddKeptTimesAsync(
        Guid roomId,
        Guid userId,
        IReadOnlyCollection<KeptTimeRequest> requests
    );

    /// <summary>Stops keeping a time free. Does nothing if someone already removed it.</summary>
    /// <returns>The room's remaining kept times.</returns>
    Task<IReadOnlyCollection<KeptTimeResponse>> RemoveKeptTimeAsync(
        Guid roomId,
        Guid userId,
        Guid keptTimeId
    );

    /// <summary>Changes the room's visibility. Only the owner may do this.</summary>
    /// <returns>Connections of users who can no longer view the room.</returns>
    Task<IReadOnlyCollection<string>> UpdateRoomVisibilityAsync(
        Guid roomId,
        Guid callerId,
        Visibility visibility
    );

    /// <summary>Adds a member or changes their role. Owners and editors may do this.</summary>
    Task SetMemberRoleAsync(Guid roomId, Guid userId, RoomRole role, Guid callerId);

    /// <summary>Removes a member. Owners and editors may do this.</summary>
    /// <returns>The removed member's connections, which have been taken out of the room.</returns>
    Task<IReadOnlyCollection<string>> RevokeMemberAccessAsync(
        Guid roomId,
        Guid userId,
        Guid callerId
    );

    /// <summary>Saves the room's pending edits.</summary>
    /// <returns>False if saving failed; the edits stay pending and are retried later.</returns>
    Task<bool> CommitChangesAsync(Guid roomId);
}
