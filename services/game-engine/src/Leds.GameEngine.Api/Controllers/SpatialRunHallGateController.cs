using System.Security.Claims;
using System.Text.Json.Serialization;
using Leds.GameEngine.Api.Middleware;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Leds.GameEngine.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v2/runs/{runId:guid}/rooms/{roomId:guid}/spatial")]
public sealed class SpatialRunHallGateController(SpatialRunStartup startup, ISpatialHallPreviewLayout layout,
    SpatialRunHallGate gate, SpatialRunHallHimlitStart start, SpatialRunHallCombatTurns turns,
    SpatialRunHallDeparture departure) : ControllerBase
{
    private const string HimlitPath = "encounters/himlit/";

    [AllowsSpatialRun]
    [HttpGet("gate")]
    public Task<IActionResult> ReadGate(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope => await gate.ReadAsync(scope, ct) is { } view ? Ok(GateView(view)) : NotFound());

    [AllowsSpatialRun]
    [HttpPost("gate")]
    public Task<IActionResult> ActOnGate(Guid runId, Guid roomId, SpatialHallGateBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            if (body.Action is null || !GateActions.TryGetValue(body.Action, out var action))
                return BadRequest(new { code = "UnknownGateAction" });
            var result = await gate.ActAsync(scope,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision, action), ct);
            var view = result.View is null ? null : GateView(result.View);
            return result.Status switch
            {
                SpatialHallGateStatus.Applied or SpatialHallGateStatus.Replayed => Ok(new { Status = result.Status.ToString(), View = view }),
                SpatialHallGateStatus.NotFound => NotFound(),
                SpatialHallGateStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), view }),
            };
        });

    [AllowsSpatialRun]
    [HttpPost(HimlitPath + "start")]
    public Task<IActionResult> StartHimlit(Guid runId, Guid roomId, SpatialHimlitStartBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await start.StartAsync(scope,
                new(body.RequestId, body.ExpectedRunRevision, body.ExpectedMovementRevision, body.ExpectedGeometryRevision), ct);
            return result.Status switch
            {
                SpatialHallStartStatus.Started or SpatialHallStartStatus.Replayed when result.View is { } view =>
                    Ok(new { view.CombatId, view.RunRevision, EncounterState = view.EncounterState.ToString(), view.OpeningEvents }),
                SpatialHallStartStatus.NotFound => NotFound(),
                SpatialHallStartStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString() }),
            };
        });

    [AllowsSpatialRun]
    [HttpGet(HimlitPath + "battle")]
    public Task<IActionResult> ReadBattle(Guid runId, Guid roomId, CancellationToken ct, [FromQuery] Guid? combatId = null) =>
        ForOwner(runId, roomId, async scope =>
        {
            var view = await turns.ReadHimlitAsync(scope, combatId, ct);
            return view is null ? NotFound() : Ok(BattleView(view));
        });

    [AllowsSpatialRun]
    [HttpPost(HimlitPath + "turns")]
    public Task<IActionResult> PlayTurn(Guid runId, Guid roomId, SpatialHallTurnBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            if (body.Action is null || !TurnActions.TryGetValue(body.Action, out var action))
                return BadRequest(new { code = "UnknownCombatAction" });
            var result = await turns.PlayHimlitAsync(scope, new(body.RequestId, body.CombatId, body.ExpectedRunRevision,
                body.ActingCombatantId, action, body.SkillKey, body.TargetCombatantId, body.ConfirmVitalitySacrifice,
                body.ChosenRegister, body.Rank), ct);
            var view = result.View is null ? null : BattleView(result.View);
            return result.Status switch
            {
                SpatialHallTurnStatus.Applied or SpatialHallTurnStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), View = view, result.Events, Logs = result.Logs ?? [] }),
                SpatialHallTurnStatus.NotFound => NotFound(),
                SpatialHallTurnStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), view }),
            };
        });

    [AllowsSpatialRun]
    [HttpPost(HimlitPath + "departure")]
    public Task<IActionResult> Depart(Guid runId, Guid roomId, SpatialHimlitDepartureBody body, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await departure.AcknowledgeAsync(scope, new(body.RequestId, body.DuelId, body.ExpectedRunRevision), ct);
            return result.Status switch
            {
                SpatialHallDepartureStatus.Applied or SpatialHallDepartureStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), result.View }),
                SpatialHallDepartureStatus.NotFound => NotFound(),
                SpatialHallDepartureStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString() }),
            };
        });

    private object GateView(SpatialHallGateView view) => new
    {
        Stage = view.Stage.ToString(), view.Registry, view.Post, view.RunRevision, view.HasClearance, view.Evidence,
        Threshold = layout.Hall.MainThreshold is { } site ? new SpatialHallGateSite("seuil-du-hall", site.Anchor, site.RangeInWorldUnits) : null,
    };

    private static object BattleView(SpatialHallBattleView view) => new
    {
        view.CombatId, view.RunRevision, EncounterState = view.EncounterState.ToString(),
        view.PendingRewardOfferId, view.Run, view.Combat,
    };

    private static readonly Dictionary<string, SpatialHallGateAction> GateActions =
        Enum.GetValues<SpatialHallGateAction>().ToDictionary(action => action.ToString(), StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, SpatialHallTurnAction> TurnActions =
        Enum.GetValues<SpatialHallTurnAction>().ToDictionary(action => action.ToString(), StringComparer.OrdinalIgnoreCase);

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!startup.Enabled || !startup.CombatEnabled) return NotFound();
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}

public sealed record SpatialHallGateBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision, string? Action);

public sealed record SpatialHimlitStartBody(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision);

public sealed record SpatialHimlitDepartureBody(Guid RequestId, Guid DuelId, [property: JsonRequired] long ExpectedRunRevision);
