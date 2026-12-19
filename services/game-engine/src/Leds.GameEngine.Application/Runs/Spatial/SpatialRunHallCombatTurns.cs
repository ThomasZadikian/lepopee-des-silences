using System.Security.Cryptography;
using System.Text.Json;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Battle = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.Spatial;

public enum SpatialHallTurnAction { Skill, EndTurn, Flee, Move }

public sealed record SpatialHallTurnOrder(Guid RequestId, Guid CombatId, long ExpectedRunRevision,
    Guid ActingCombatantId, SpatialHallTurnAction Action, string? SkillKey = null,
    Guid? TargetCombatantId = null, bool ConfirmVitalitySacrifice = false, string? ChosenRegister = null, string? Rank = null);

public enum SpatialHallTurnStatus
{
    Applied, Replayed, NotFound, BadRequest, DuplicatePayload, StaleRun, BattleNotActive, WrongActor,
}

public sealed record SpatialHallBattleView(Guid CombatId, long RunRevision, SpatialHallEncounterState EncounterState,
    Guid? PendingRewardOfferId, RunDto Run, TacticalCombatRuntimeDto? Combat);

public sealed record SpatialHallTurnResult(SpatialHallTurnStatus Status, SpatialHallBattleView? View = null,
    IReadOnlyCollection<CombatLogEntryDto>? Logs = null, IReadOnlyList<TacticalCombatEventDto>? EventBatch = null)
{
    public IReadOnlyList<TacticalCombatEventDto> Events => EventBatch ?? [];
}

/// <summary>Internal shared-rule adapter for one Hall encounter. Legacy graph routes never reach this adapter.</summary>
public sealed class SpatialRunHallCombatTurns(ISpatialRunCombatTransaction transactions, IRunRepository runs,
    UseTacticalSkillCommandHandler useSkill, EndTacticalTurnCommandHandler endTurn, FleeSideBattleCommandHandler flee, MoveSideBattleRankCommandHandler move)
{
    private static readonly Leds.GameEngine.Domain.Nodes.NodeId Site = SpatialRunHallCombatStart.WatcherSiteId;

    public async Task<SpatialHallBattleView?> ReadAsync(SpatialRunScope scope, Guid? combatId, CancellationToken ct)
    {
        var reading = await transactions.ExecuteAsync(scope, (run, _, _) =>
        {
            var id = run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, Site)?.CombatId.Value;
            return Task.FromResult(new BattleReading(id is { } known && (combatId is null || combatId == known)
                ? View(run, known) : null));
        }, ct);
        return reading?.View;
    }

    private sealed record BattleReading(SpatialHallBattleView? View);

    public async Task<SpatialHallTurnResult> PlayAsync(SpatialRunScope scope, SpatialHallTurnOrder order,
        CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.CombatId == Guid.Empty || order.ActingCombatantId == Guid.Empty
            || order.ExpectedRunRevision < 0 || !Enum.IsDefined(order.Action)
            || (order.Action == SpatialHallTurnAction.Move
                ? order.Rank is null || order.Rank.Length > 20
                : order.Rank is not null)
            || (order.Action == SpatialHallTurnAction.Skill
                ? string.IsNullOrWhiteSpace(order.SkillKey) || order.SkillKey.Length > 160 || order.ChosenRegister?.Length > 64
                : order.SkillKey is not null || order.TargetCombatantId is not null
                    || order.ConfirmVitalitySacrifice || order.ChosenRegister is not null))
            return new(SpatialHallTurnStatus.BadRequest);

        return await transactions.ExecuteAsync(scope, (run, _, token) => PlayLocked(run, order, token), ct)
            ?? new(SpatialHallTurnStatus.NotFound);
    }

    private async Task<SpatialHallTurnResult> PlayLocked(Run run, SpatialHallTurnOrder order, CancellationToken ct)
    {
        var start = run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, Site);
        if (start?.CombatId.Value != order.CombatId)
            return new(SpatialHallTurnStatus.NotFound);
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(order)));
        if (start.RequestId == order.RequestId) return new(SpatialHallTurnStatus.DuplicatePayload);
        if (run.GetSpatialHallTurnFingerprint(Site, order.RequestId) is { } recorded)
            return recorded == fingerprint ? new(SpatialHallTurnStatus.Replayed, View(run, order.CombatId))
                : new(SpatialHallTurnStatus.DuplicatePayload);
        if (run.Revision != order.ExpectedRunRevision)
            return new(SpatialHallTurnStatus.StaleRun, View(run, order.CombatId));
        if (Active(run, order.CombatId) is not { } combat)
            return new(SpatialHallTurnStatus.BattleNotActive, View(run, order.CombatId));
        if (combat.ActiveCombatantId != order.ActingCombatantId
            || !combat.Allies.Any(ally => ally.Id.Value == order.ActingCombatantId && !ally.IsDefeated))
            return new(SpatialHallTurnStatus.WrongActor);

        run.RecordSpatialHallTurn(Site, combat.Id, order.RequestId, fingerprint);
        RewardOffer? reward = null;
        IReadOnlyCollection<CombatLogEntryDto> logs;
        IReadOnlyList<TacticalCombatEventDto> events = [];
        switch (order.Action)
        {
            case SpatialHallTurnAction.Skill:
                (reward, logs, events) = await useSkill.ExecuteAsync(run, combat,
                    new(run.Id.Value, order.SkillKey!, order.TargetCombatantId,
                        order.ConfirmVitalitySacrifice, order.ActingCombatantId, order.ChosenRegister), ct);
                break;
            case SpatialHallTurnAction.EndTurn:
                (reward, logs, events) = await endTurn.ExecuteAsync(run, combat,
                    new(run.Id.Value, order.ActingCombatantId), ct);
                break;
            case SpatialHallTurnAction.Move:
                (reward, logs, events) = await move.ExecuteAsync(run, combat,
                    new(run.Id.Value, order.Rank!, order.ActingCombatantId), ct);
                break;
            case SpatialHallTurnAction.Flee:
                logs = flee.Execute(run, combat, new(run.Id.Value, order.ActingCombatantId));
                break;
            default:
                throw new InvalidOperationException("Unsupported spatial combat action.");
        }

        if (reward is null) await runs.UpdateAsync(run, ct);
        else await runs.UpdateWithRewardAsync(run, reward, ct);
        return new(SpatialHallTurnStatus.Applied, View(run, order.CombatId, combat), logs, events);
    }

    private static Battle? Active(Run run, Guid combatId) =>
        run.Status == RunStatus.Active && !run.HasPendingRewardOffer && run.ActiveCombatId?.Value == combatId
        && run.ActiveTacticalCombat is { Status: CombatStatus.Active } combat
        && combat.Id.Value == combatId && combat.RoomId == run.CurrentRoomId && combat.NodeId == Site
        && run.GetSpatialHallEncounterState(run.CurrentRoomId, Site) == SpatialHallEncounterState.Active
            ? combat : null;

    private static SpatialHallBattleView View(Run run, Guid combatId, Battle? executed = null)
    {
        var combat = executed ?? Active(run, combatId);
        return new(combatId, run.Revision, run.GetSpatialHallEncounterState(run.CurrentRoomId, Site),
            run.PendingRewardOfferId?.Value, RunDto.FromDomain(run),
            combat is null ? null : TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run));
    }
}
