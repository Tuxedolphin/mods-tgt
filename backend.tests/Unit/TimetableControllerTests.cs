using System.Security.Claims;
using Backend.Controllers;
using Backend.DTOs;
using Backend.Hubs;
using Backend.Hubs.Clients;
using Backend.Services.Rooms;
using Backend.Services.Timetables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using Shouldly;

namespace Backend.Tests.Unit;

public class TimetableControllerTests
{
    [Fact]
    public async Task GetSharedTimetablesAsync_ReturnsAuthenticatedUsersSharedTimetables()
    {
        var userId = Guid.NewGuid();
        var service = Substitute.For<ITimetableService>();
        var expected = new List<TimetableOverviewResponse>
        {
            new()
            {
                Id = Guid.NewGuid(),
                Name = "Shared timetable",
                Semester = 1,
                AcademicYear = "2026-2027",
                CreatedAt = DateTime.UtcNow,
                Profile = new ProfileResponse(
                    userId,
                    "Test user",
                    "test-user",
                    null,
                    null,
                    null
                ),
                Timetables = [],
            },
        };
        service.GetSharedTimetablesAsync(userId).Returns(expected);

        var controller = CreateController(userId, service);

        var result = await controller.GetSharedTimetablesAsync();

        var okResult = result.Result.ShouldBeOfType<OkObjectResult>();
        okResult.Value.ShouldBeSameAs(expected);
        await service.Received(1).GetSharedTimetablesAsync(userId);
    }

    [Fact]
    public async Task UpdateTimetableAsync_RoomOpen_SendsTheRoomItsTimetables()
    {
        var userId = Guid.NewGuid();
        var roomId = Guid.NewGuid();
        var request = new UpdateTimetableRequest { Name = "Renamed" };
        var service = Substitute.For<ITimetableService>();
        service.UpdateTimetableAsync(roomId, request, userId).Returns(roomId);
        var roomService = Substitute.For<IRoomService>();
        IReadOnlyCollection<TimetableDetailedResponse> timetables = [];
        roomService.GetOpenRoomTimetablesAsync(roomId).Returns(timetables);
        var hub = Substitute.For<IHubContext<RoomHub, IRoomHubClient>>();
        var group = Substitute.For<IRoomHubClient>();
        hub.Clients.Group(roomId.ToString()).Returns(group);

        var result = await CreateController(userId, service, roomService, hub)
            .UpdateTimetableAsync(roomId, request);

        result.ShouldBeOfType<NoContentResult>();
        await group.Received(1).ReceiveTimetableUpdate(timetables);
    }

    [Fact]
    public async Task UpdateTimetableAsync_RoomNotOpen_SendsNothing()
    {
        var userId = Guid.NewGuid();
        var id = Guid.NewGuid();
        var request = new UpdateTimetableRequest { Name = "Renamed" };
        var service = Substitute.For<ITimetableService>();
        service.UpdateTimetableAsync(id, request, userId).Returns((Guid?)null);
        var hub = Substitute.For<IHubContext<RoomHub, IRoomHubClient>>();

        var result = await CreateController(userId, service, hub: hub)
            .UpdateTimetableAsync(id, request);

        result.ShouldBeOfType<NoContentResult>();
        hub.Clients.DidNotReceiveWithAnyArgs().Group(default!);
    }

    private static TimetableController CreateController(
        Guid userId,
        ITimetableService service,
        IRoomService? roomService = null,
        IHubContext<RoomHub, IRoomHubClient>? hub = null
    ) =>
        new(
            service,
            roomService ?? Substitute.For<IRoomService>(),
            hub ?? Substitute.For<IHubContext<RoomHub, IRoomHubClient>>()
        )
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(
                        new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, userId.ToString())],
                            "test"
                        )
                    ),
                },
            },
        };
}
