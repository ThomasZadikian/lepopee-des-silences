using System.Security.Claims;
using System.Text.Json.Serialization;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial/hall-caches")]
public sealed class SpatialRunHallCachesController(SpatialRunStartup startup, SpatialRunHallCaches caches) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpGet]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => await caches.ReadAsync(scope, ct) is { } view ? Ok(Wire(view)) : NotFound());

    [AllowsSpatialRun]
    [HttpPost("{anchorId}/collect")]
    public Task<IActionResult> Collect(Guid runId, Guid roomId, string anchorId, SpatialHallCacheBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await caches.CollectAsync(scope, anchorId,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision), ct);
            var view = result.View is { } current ? Wire(current) : null;
            return result.Status switch
            {
                SpatialHallCacheStatus.Applied or SpatialHallCacheStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), View = view }),
                SpatialHallCacheStatus.NotFound => NotFound(),
                SpatialHallCacheStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), view }),
            };
        });

    private static object Wire(SpatialHallCachesView view) => new
    {
        view.RunRevision,
        Caches = view.Caches.Select(cache => new { cache.AnchorId, cache.Cell, cache.Range, cache.Amount, State = cache.State.ToString() }),
    };

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!startup.Enabled) return NotFound();
        var principal = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(principal, out var owner) || owner == Guid.Empty) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}

public sealed record SpatialHallCacheBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision);
