using System.Security.Claims;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial")]
public sealed class SpatialRunHallController(SpatialRunHallNavigation navigation, SpatialRunHallEncounterPreview encounters,
    IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpPost("session")]
    public Task<IActionResult> Open(Guid runId, Guid roomId, CancellationToken cancellationToken) =>
        ForOwner(runId, roomId, async scope => SpatialHallHttpResult.Map(this, await navigation.OpenAsync(scope, cancellationToken)));

    [AllowsSpatialRun]
    [HttpGet("session")]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken cancellationToken) =>
        ForOwner(runId, roomId, async scope => SpatialHallHttpResult.Map(this, await navigation.ReadAsync(scope, cancellationToken)));

    [AllowsSpatialRun]
    [HttpPost("commands")]
    public Task<IActionResult> Command(Guid runId, Guid roomId, SpatialPreviewOrder order, CancellationToken cancellationToken) =>
        ForOwner(runId, roomId, async scope => SpatialHallHttpResult.Map(this, await navigation.MoveAsync(scope, order, cancellationToken)));

    [AllowsSpatialRun]
    [HttpGet("encounters")]
    public Task<IActionResult> Encounters(Guid runId, Guid roomId, CancellationToken cancellationToken) =>
        ForOwner(runId, roomId, async scope =>
        {
            var response = await encounters.ReadAsync(scope, cancellationToken);
            return response is null ? NotFound() : Ok(response);
        });

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("HallSpatialRun:Enabled"))
            return NotFound();
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty)
            return Unauthorized();

        Response.Headers.CacheControl = "no-store";
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}
