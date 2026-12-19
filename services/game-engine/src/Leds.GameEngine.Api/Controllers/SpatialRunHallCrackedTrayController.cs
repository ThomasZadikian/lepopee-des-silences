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
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial/encounters/plateau-fele")]
public sealed class SpatialRunHallCrackedTrayController(SpatialRunStartup startup, SpatialRunHallCrackedTray tray) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpGet]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => await tray.ReadAsync(scope, ct) is { } view ? Ok(Wire(view)) : NotFound());

    [AllowsSpatialRun]
    [HttpPost]
    public Task<IActionResult> Choose(Guid runId, Guid roomId, SpatialHallCrackedTrayBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await tray.ChooseAsync(scope,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision, body.ChoiceId), ct);
            var view = result.View is null ? null : Wire(result.View);
            return result.Status switch
            {
                SpatialHallCrackedTrayStatus.Applied or SpatialHallCrackedTrayStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), View = view }),
                SpatialHallCrackedTrayStatus.NotFound => NotFound(),
                SpatialHallCrackedTrayStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), view }),
            };
        });

    private static object Wire(SpatialHallCrackedTrayView view) => new
    {
        view.SiteId, view.ApproachCell, view.Range, view.RunRevision, State = view.State.ToString(),
        view.Encounter, view.Result,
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

public sealed record SpatialHallCrackedTrayBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision, string? ChoiceId);
