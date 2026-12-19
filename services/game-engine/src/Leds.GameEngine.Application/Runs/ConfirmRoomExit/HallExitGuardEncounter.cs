using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

namespace Leds.GameEngine.Application.Runs.ConfirmRoomExit;

/// <summary>A starter encounter only, independent of the legacy endgame Him’Lit.</summary>
public sealed class HallExitGuardEncounter(
    IRunRepository runs, ICombatFactory combatFactory, ICatalogContentGateway catalog,
    ITacticalCombatFactory tacticalFactory, ITacticalEnemyTurnDriver enemyTurns,
    ICombatResolutionService outcomes, IClock clock)
{
    public async Task<ConfirmRoomExitResponse> OpenAsync(Run run, NodeId node, CancellationToken ct)
    {
        if (run.ActiveTacticalCombat is { } existing
            && existing.RoomId == run.CurrentRoomId && existing.NodeId == node)
        {
            // HTTP replay after a lost response: do not recreate actors or replay enemy turns.
            return new(RunDto.FromDomain(run), Project(run, existing));
        }

        run.SelectHallExitGuard(node);
        var (combat, events) = await HallHimlitBattlePreparation.BuildAsync(run, node, spatial: false,
            combatFactory, catalog, tacticalFactory, enemyTurns, clock, ct);
        var reward = combat.Status is CombatStatus.Completed or CombatStatus.Failed
            ? await outcomes.ApplyOutcomeAsync(run, combat, clock.UtcNow, ct) : null;

        if (reward is null) await runs.UpdateAsync(run, ct);
        else await runs.UpdateWithRewardAsync(run, reward, ct);

        return new(RunDto.FromDomain(run), Project(run, combat), events, HallExitGuardStarted: true);
    }

    private static TacticalCombatRuntimeDto Project(Run run, Domain.Combats.Tactical.TacticalCombat combat) =>
        TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run);
}
