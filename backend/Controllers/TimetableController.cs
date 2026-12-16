using Backend.DTOs;
using Backend.Hubs;
using Backend.Hubs.Clients;
using Backend.Services.Rooms;
using Backend.Services.Timetables;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Backend.Controllers;

[ApiController]
[Route("[controller]")]
[Authorize]
public class TimetableController(
    ITimetableService service,
    IRoomService roomService,
    IHubContext<RoomHub, IRoomHubClient> roomHub
) : BaseController
{
    private readonly ITimetableService _service = service;
    private readonly IRoomService _roomService = roomService;
    private readonly IHubContext<RoomHub, IRoomHubClient> _roomHub = roomHub;

    [HttpPost]
    public async Task<ActionResult<TimetableResponse>> CreateTimetable(
        [FromBody] CreateTimetableRequest request
    )
    {
        TimetableResponse timetable = await _service.CreateTimetableAsync(request, GetUserId());

        return CreatedAtRoute(nameof(GetTimetableByIdAsync), new { id = timetable.Id }, timetable);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteTimetableAsync([FromRoute] Guid id)
    {
        await _service.DeleteTimetableAsync(id, GetUserId());

        return NoContent();
    }

    [HttpGet]
    public async Task<ActionResult<List<TimetableSummaryResponse>>> GetTimetables()
    {
        var timetables = await _service.GetTimetablesAsync(GetUserId());
        return Ok(timetables);
    }

    [HttpGet("{id}", Name = nameof(GetTimetableByIdAsync))]
    public async Task<ActionResult<TimetableResponse>> GetTimetableByIdAsync([FromRoute] Guid id)
    {
        var timetable = await _service.GetTimetableByIdAsync(id, GetUserId());
        return Ok(timetable);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateTimetableAsync(
        [FromRoute] Guid id,
        [FromBody] UpdateTimetableRequest request
    )
    {
        // People in the open room would otherwise keep the old version and save it back
        if (
            await _service.UpdateTimetableAsync(id, request, GetUserId()) is { } roomId
            && await _roomService.GetOpenRoomTimetablesAsync(roomId) is { } timetables
        )
            await _roomHub.Clients.Group(roomId.ToString()).ReceiveTimetableUpdate(timetables);

        return NoContent();
    }

    [HttpGet("shared")]
    public async Task<ActionResult<List<SharedTimetableSummaryResponse>>> GetSharedTimetablesAsync()
    {
        var timetables = await _service.GetSharedTimetablesAsync(GetUserId());

        return Ok(timetables);
    }
}
