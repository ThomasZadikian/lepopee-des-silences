using System.Security.Claims;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial/encounters/veilleur-tapis/ground-loot")]
public sealed class SpatialRunHallGroundLootController(SpatialRunStartup startup, SpatialRunHallGroundLoot loot) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpGet]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
            await loot.ReadAsync(scope, ct) is { } view ? Ok(view) : NotFound());

    [AllowsSpatialRun]
    [HttpPost]
    public Task<IActionResult> Act(Guid runId, Guid roomId, SpatialHallGroundLootOrder order, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await loot.ActAsync(scope, order, ct);
            return result.Status switch
            {
                SpatialHallGroundLootStatus.Applied or SpatialHallGroundLootStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), result.View, result.Run }),
                SpatialHallGroundLootStatus.NotFound or SpatialHallGroundLootStatus.ItemNotFound => NotFound(),
                SpatialHallGroundLootStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), result.View }),
            };
        });

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!startup.Enabled) return NotFound();
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        // Keep already-earned loot reachable even if spawning new spatial combats is switched off.
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}
