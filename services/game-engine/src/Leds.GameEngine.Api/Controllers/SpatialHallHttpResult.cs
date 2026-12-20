using Leds.GameEngine.Application.Runs.Spatial;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

internal static class SpatialHallHttpResult
{
    internal static IActionResult Map(ControllerBase controller, SpatialPreviewResult result)
    {
        return result.Status switch
        {
            SpatialPreviewStatus.Ok => controller.Ok(result.View),
            SpatialPreviewStatus.NotFound => controller.NotFound(),
            SpatialPreviewStatus.BadRequest => controller.BadRequest(new { code = "invalid_spatial_command" }),
            SpatialPreviewStatus.StaleRevision => controller.Conflict(new { code = "stale_revision" }),
            SpatialPreviewStatus.StaleGeometry => controller.Conflict(new { code = "stale_geometry" }),
            SpatialPreviewStatus.DuplicatePayload => controller.Conflict(new { code = "duplicate_payload" }),
            SpatialPreviewStatus.Unreachable => controller.UnprocessableEntity(new { code = "unreachable" }),
            SpatialPreviewStatus.StaleInteractionRevision => controller.Conflict(new { code = "stale_interaction_revision" }),
            SpatialPreviewStatus.NotArrived => controller.Conflict(new { code = "not_arrived" }),
            SpatialPreviewStatus.OutOfRange => controller.UnprocessableEntity(new { code = "out_of_range" }),
            SpatialPreviewStatus.Obscured => controller.UnprocessableEntity(new { code = "obscured" }),
            SpatialPreviewStatus.InvalidInteractionState => controller.Conflict(new { code = "invalid_interaction_state" }),
            _ => controller.Conflict(new { code = "spatial_busy" }),
        };
    }
}
