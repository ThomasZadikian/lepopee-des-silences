using System.Security.Claims;
using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Runs.HallSconces;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/hall-sconces")]
public sealed class HallSconcesController(ISender sender) : ControllerBase
{
    [HttpPut]
    public async Task<ActionResult<HallSconcesResponse>> Set(Guid runId, Guid roomId,
        [FromBody] SetHallSconcesRequest request, CancellationToken cancellationToken)
    {
        var subject = User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(subject, out var playerId))
            return Unauthorized();

        return Ok(await sender.Send(
            new SetHallSconcesCommand(runId, roomId, playerId, request.Extinguished), cancellationToken));
    }
}

public sealed record SetHallSconcesRequest([property: JsonRequired] bool Extinguished);
