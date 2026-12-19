using System.Security.Claims;
using Leds.GameEngine.Application.Runs.Spatial;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/hall-spatial-preview")]
public sealed class HallSpatialPreviewController(SpatialHallPreviewService preview,
    IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    [HttpPost("session")]
    public Task<IActionResult> Open(CancellationToken cancellationToken) =>
        ForOwner(owner => preview.OpenAsync(owner, cancellationToken));

    [HttpGet("session/{roomInstanceId:guid}")]
    public Task<IActionResult> Read(Guid roomInstanceId, CancellationToken cancellationToken) =>
        ForOwner(owner => preview.ReadAsync(owner, roomInstanceId, cancellationToken));

    [HttpPost("commands")]
    public Task<IActionResult> Command(SpatialPreviewOrder order, CancellationToken cancellationToken) =>
        ForOwner(owner => preview.ExecuteAsync(owner, order, cancellationToken));

    [HttpPost("session/{roomInstanceId:guid}/interactions")]
    public Task<IActionResult> Interact(Guid roomInstanceId, SpatialPreviewInteractionOrder order,
        CancellationToken cancellationToken) =>
        ForOwner(owner => roomInstanceId == order.RoomInstanceId
            ? preview.InteractAsync(owner, order, cancellationToken)
            : Task.FromResult(new SpatialPreviewResult(SpatialPreviewStatus.BadRequest)));

    private async Task<IActionResult> ForOwner(Func<Guid, Task<SpatialPreviewResult>> getResult)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("HallSpatialPreview:Enabled"))
            return NotFound();

        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty)
            return Unauthorized();

        Response.Headers.CacheControl = "no-store";
        var result = await getResult(owner);
        return result.Status switch
        {
            SpatialPreviewStatus.Ok => Ok(result.View),
            SpatialPreviewStatus.NotFound => NotFound(),
            SpatialPreviewStatus.BadRequest => BadRequest(new { code = "invalid_spatial_command" }),
            SpatialPreviewStatus.StaleRevision => Conflict(new { code = "stale_revision" }),
            SpatialPreviewStatus.StaleGeometry => Conflict(new { code = "stale_geometry" }),
            SpatialPreviewStatus.DuplicatePayload => Conflict(new { code = "duplicate_payload" }),
            SpatialPreviewStatus.Unreachable => UnprocessableEntity(new { code = "unreachable" }),
            SpatialPreviewStatus.StaleInteractionRevision => Conflict(new { code = "stale_interaction_revision" }),
            SpatialPreviewStatus.NotArrived => Conflict(new { code = "not_arrived" }),
            SpatialPreviewStatus.OutOfRange => UnprocessableEntity(new { code = "out_of_range" }),
            SpatialPreviewStatus.Obscured => UnprocessableEntity(new { code = "obscured" }),
            SpatialPreviewStatus.InvalidInteractionState => Conflict(new { code = "invalid_interaction_state" }),
            _ => Conflict(new { code = "spatial_busy" }),
        };
    }
}
