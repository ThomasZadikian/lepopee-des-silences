using System.Security.Claims;
using System.Text.Json.Serialization;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Runs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial/palace")]
public sealed class SpatialRunPalaceController(SpatialRunStartup startup, SpatialRunPalaceDiscovery discoveries,
    SpatialRunPalaceChoices choices) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpGet]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => await discoveries.ReadAsync(scope, ct) is { } view ? Ok(Wire(view)) : NotFound());

    [AllowsSpatialRun]
    [HttpPost("discoveries")]
    public Task<IActionResult> Inspect(Guid runId, Guid roomId, SpatialPalaceDiscoveryBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var landmark = body.Landmark switch
            {
                nameof(SpatialPalaceLandmark.First) => SpatialPalaceLandmark.First,
                nameof(SpatialPalaceLandmark.Second) => SpatialPalaceLandmark.Second,
                _ => (SpatialPalaceLandmark?)null,
            };
            if (landmark is null) return BadRequest(new { code = nameof(SpatialPalaceDiscoveryStatus.BadRequest) });

            var result = await discoveries.InspectAsync(scope,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision, landmark.Value), ct);
            var view = result.View is { } projection ? Wire(projection) : null;
            return result.Status switch
            {
                SpatialPalaceDiscoveryStatus.Applied or SpatialPalaceDiscoveryStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), View = view }),
                SpatialPalaceDiscoveryStatus.NotFound => NotFound(),
                SpatialPalaceDiscoveryStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), view }),
            };
        });

    [AllowsSpatialRun]
    [HttpPost("choices")]
    public Task<IActionResult> Choose(Guid runId, Guid roomId, SpatialPalaceChoiceBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await choices.ChooseAsync(scope,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision,
                    body.OfferId, body.ChoiceId), ct);
            return result.Status switch
            {
                SpatialPalaceChoiceStatus.Applied or SpatialPalaceChoiceStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), result.RunRevision, result.Ambience }),
                SpatialPalaceChoiceStatus.NotFound => NotFound(),
                SpatialPalaceChoiceStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), result.RunRevision, result.Ambience }),
            };
        });

    private static object Wire(SpatialPalaceDiscoveryView view) => new
    {
        view.RunRevision, view.Ambience,
        Sites = view.Sites.Select(site => new { Landmark = site.Landmark.ToString(), site.Cell, site.Range, site.Discovered }),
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

public sealed record SpatialPalaceDiscoveryBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision, string Landmark);

public sealed record SpatialPalaceChoiceBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision,
    string OfferId, string ChoiceId);
