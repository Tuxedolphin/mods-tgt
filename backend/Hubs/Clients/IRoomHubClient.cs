using Backend.DTOs;
using Backend.Models;

namespace Backend.Hubs.Clients;

/// <summary>Events the room hub sends to clients.</summary>
public interface IRoomHubClient
{
    /// <summary>The room's timetables changed. Carries every timetable, main timetable first.</summary>
    Task ReceiveTimetableUpdate(IReadOnlyCollection<TimetableDetailedResponse> timetables);

    /// <summary>Someone joined, left, or had their role changed.</summary>
    Task ReceiveRoomMembersUpdate(IReadOnlyCollection<RoomMemberResponse> members);

    Task ReceiveRoomVisibilityUpdate(Visibility visibility);

    /// <summary>The times the room keeps free changed. Carries all of them.</summary>
    Task ReceiveKeptTimesUpdate(IReadOnlyCollection<KeptTimeResponse> keptTimes);

    /// <summary>Someone found a suggestion for everyone, ready to fetch from the optimiser endpoint.</summary>
    Task ReceiveBetterFit(Guid requestedBy);

    /// <summary>
    /// This connection lost access to the room (removed by a member, or the room was made
    /// restricted) and has been taken out of it.
    /// </summary>
    Task RemovedFromRoom(Guid roomId);
}
