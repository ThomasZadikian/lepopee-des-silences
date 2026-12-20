using Leds.GameEngine.Application.Runs.StartRun;
using System.Text.Json.Serialization;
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
    SpatialRunHallCombatStart combatStart, SpatialRunHallCombatTurns combatTurns, SpatialRunHallCombatRewards combatRewards,
    SpatialRunHallRest rest, SpatialRunStartup startup) : ControllerBase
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
            if (response is null) return NotFound();
            if (!CombatEnabled || response.Encounters.Count == 0) return Ok(response);
            var engagement = await combatTurns.ReadAsync(scope, null, cancellationToken);
            return Ok(new SpatialRunHallEncounters(engagement is null
                ? response.Encounters.Select(site => site with { Enabled = true }).ToArray() : []));
        });

    [AllowsSpatialRun]
    [HttpGet("rest")]
    public Task<IActionResult> RestSite(Guid runId, Guid roomId, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var site = await rest.ReadAsync(scope, ct);
            return site is null ? NotFound() : Ok(site);
        });

    [AllowsSpatialRun]
    [HttpPost("rest")]
    public Task<IActionResult> Rest(Guid runId, Guid roomId, SpatialHallRestOrder order, CancellationToken ct) =>
        ForOwner(runId, roomId, async scope =>
        {
            var result = await rest.UseAsync(scope, order, ct);
            return result.Status switch
            {
                SpatialHallRestStatus.Rested or SpatialHallRestStatus.Replayed =>
                    Ok(new { Status = result.Status.ToString(), result.Site, result.Run }),
                SpatialHallRestStatus.NotFound => NotFound(),
                SpatialHallRestStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString(), result.Site }),
            };
        });

    private const string WatcherPath = "encounters/veilleur-tapis/";
    private bool CombatEnabled => startup.CombatEnabled;

    [AllowsSpatialRun]
    [HttpPost(WatcherPath + "start")]
    public Task<IActionResult> StartWatcher(Guid runId, Guid roomId, SpatialHallStartOrder order, CancellationToken ct) =>
        ForCombatOwner(runId, roomId, async scope =>
        {
            var result = await combatStart.StartWatcherAsync(scope, order, ct);
            if (result.View is { } view)
                return Ok(new { view.CombatId, view.RunRevision, EncounterState = view.EncounterState.ToString(), view.OpeningEvents });
            return result.Status switch
            {
                SpatialHallStartStatus.NotFound => NotFound(),
                SpatialHallStartStatus.BadRequest => BadRequest(new { code = result.Status.ToString() }),
                _ => Conflict(new { code = result.Status.ToString() }),
            };
        });

    [AllowsSpatialRun]
    [HttpGet(WatcherPath + "battle")]
    public Task<IActionResult> WatcherBattle(Guid runId, Guid roomId, CancellationToken ct) =>
        ForCombatOwner(runId, roomId, async scope =>
        {
            var view = await combatTurns.ReadAsync(scope, null, ct);
            return view is null ? NotFound() : Ok(BattleView(view));
        });

    [AllowsSpatialRun]
    [HttpPost(WatcherPath + "turns")]
    public Task<IActionResult> WatcherTurn(Guid runId, Guid roomId, SpatialHallTurnBody body, CancellationToken ct) =>
        ForCombatOwner(runId, roomId, async scope =>
        {
            if (body.Action is null || !TurnActions.TryGetValue(body.Action, out var action))
                return BadRequest(new { code = "UnknownCombatAction" });
            var result = await combatTurns.PlayAsync(scope, new(body.RequestId, body.CombatId, body.ExpectedRunRevision,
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
    [HttpGet(WatcherPath + "reward")]
    public Task<IActionResult> WatcherReward(Guid runId, Guid roomId, CancellationToken ct) =>
        ForCombatOwner(runId, roomId, async scope =>
        {
            var offer = await combatRewards.ReadPendingAsync(scope, ct);
            return offer is null ? NotFound() : Ok(offer);
        });

    [AllowsSpatialRun]
    [HttpPost(WatcherPath + "reward")]
    public Task<IActionResult> ChooseWatcherReward(Guid runId, Guid roomId, SpatialHallRewardOrder order, CancellationToken ct) =>
        ForCombatOwner(runId, roomId, async scope =>
        {
            if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0 || order.CombatId == Guid.Empty
                || order.OfferId == Guid.Empty || order.ChoiceId == Guid.Empty)
                return BadRequest(new { code = "InvalidRewardRequest" });
            var result = await combatRewards.ClaimAsync(scope, order, ct);
            return result is null ? NotFound() : Ok(result);
        });

    private static readonly Dictionary<string, SpatialHallTurnAction> TurnActions =
        Enum.GetValues<SpatialHallTurnAction>().ToDictionary(action => action.ToString(), StringComparer.OrdinalIgnoreCase);

    private static object BattleView(SpatialHallBattleView view) => new
    {
        view.CombatId, view.RunRevision, EncounterState = view.EncounterState.ToString(),
        view.PendingRewardOfferId, view.Run, view.Combat,
    };

    private Task<IActionResult> ForCombatOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action) =>
        CombatEnabled ? ForOwner(runId, roomId, action) : Task.FromResult<IActionResult>(NotFound());

    private async Task<IActionResult> ForOwner(Guid runId, Guid roomId, Func<SpatialRunScope, Task<IActionResult>> action)
    {
        if (!startup.Enabled)
            return NotFound();
        var subject = User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(subject, out var owner) || owner == Guid.Empty)
            return Unauthorized();

        Response.Headers.CacheControl = "no-store";
        return await action(new SpatialRunScope(owner, runId, roomId));
    }
}


public sealed record SpatialHallTurnBody(Guid RequestId, Guid CombatId,
    [property: JsonRequired] long ExpectedRunRevision, Guid ActingCombatantId, string? Action,
    string? SkillKey = null, Guid? TargetCombatantId = null, bool ConfirmVitalitySacrifice = false,
    string? ChosenRegister = null, string? Rank = null);
