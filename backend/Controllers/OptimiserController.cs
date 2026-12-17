using Backend.DTOs;
using Backend.Hubs;
using Backend.Hubs.Clients;
using Backend.Models;
using Backend.Services.Optimiser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;

namespace Backend.Controllers;

/// <summary>Suggestions for a room that is open in the planner.</summary>
[ApiController]
[Route("[controller]/room/{roomId:guid}")]
[Authorize]
public class OptimiserController(
    OptimiserService service,
    IHubContext<RoomHub, IRoomHubClient> roomHub
) : BaseController
{
    public const string RateLimitPolicy = "optimiser-solve";

    /// <summary>The caller's preferences, or no content if they never set any.</summary>
    [HttpGet("preferences")]
    public async Task<ActionResult<PreferencePayload>> GetPreferences([FromRoute] Guid roomId) =>
        await service.GetPreferencesAsync(roomId, GetUserId()) is { } payload ? Ok(payload) : NoContent();

    [HttpPut("preferences")]
    public async Task<IActionResult> SetPreferences(
        [FromRoute] Guid roomId,
        [FromBody] PreferencePayload payload
    )
    {
        await service.SetPreferencesAsync(roomId, GetUserId(), payload);
        return NoContent();
    }

    /// <summary>Answers once solved, which takes a few seconds in a full room.</summary>
    [HttpPost("solve")]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<ActionResult<SolveResponse>> Solve(
        [FromRoute] Guid roomId,
        [FromBody] SolveRequest request,
        CancellationToken ct
    )
    {
        var userId = GetUserId();
        var response = await service.SolveAsync(roomId, userId, request, ct);
        if (request.Scope == SolveScope.Everyone && response.Solutions[0].Changes.Count > 0)
            await roomHub.Clients.Group(roomId.ToString()).ReceiveBetterFit(userId);
        return Ok(response);
    }

    [HttpGet("result")]
    public async Task<ActionResult<SolveResponse>> GetResult([FromRoute] Guid roomId) =>
        Ok(await service.GetResultAsync(roomId, GetUserId()));
}
