using System.Security.Claims;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial/merchant")]
public sealed class SpatialRunHallMerchantController(SpatialRunStartup startup, SpatialRunHallMerchant merchant) : ControllerBase
{
    [AllowsSpatialRun]
    [HttpGet]
    public Task<IActionResult> Read(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => await merchant.ReadAsync(scope, ct) is { } view ? Ok(view) : NotFound());

    [AllowsSpatialRun]
    [HttpPost]
    public Task<IActionResult> Trade(Guid runId, Guid roomId, SpatialHallMerchantOrder order, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => Reply(await merchant.TradeAsync(scope, order, ct)));

    [AllowsSpatialRun]
    [HttpPost("recover")]
    public Task<IActionResult> Recover(Guid runId, Guid roomId, SpatialHallMerchantRecovery order, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => Reply(await merchant.RecoverAsync(scope, order, ct)));

    private IActionResult Reply(SpatialHallMerchantResult result) => result.Status switch
    {
        SpatialHallMerchantStatus.Purchased or SpatialHallMerchantStatus.Sold or SpatialHallMerchantStatus.Replayed
            or SpatialHallMerchantStatus.Pending or SpatialHallMerchantStatus.InsufficientFunds =>
            Ok(new { Status = result.Status.ToString(), result.View, result.Run }),
        SpatialHallMerchantStatus.NotFound => NotFound(),
        SpatialHallMerchantStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
        _ => Conflict(new { code = result.Status.ToString(), result.View }),
    };

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!startup.Enabled) return NotFound();
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}
