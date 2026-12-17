using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>Completes the committed action before starting any following enemy activations.</summary>
internal static class SideBattleTurn
{
    internal static TacticalEnemyTurnsResult Apply(
        Domain.Combats.Tactical.TacticalCombat combat, ITacticalEnemyTurnDriver? enemyTurns)
    {
        combat.FailIfAllAlliesDefeated();
        combat.CompleteIfAllEnemiesDefeated();
        if (combat.Status != CombatStatus.Active)
            return new([], []);

        if (enemyTurns is null)
            throw new InvalidOperationException("Side battle turns require an enemy turn driver.");

        combat.AdvanceToNextCombatant();
        var ticks = TacticalImpactRecorder.BuildTickEvents(combat);
        var following = enemyTurns.PlayWhileEnemyHasInitiative(combat);
        return ticks.Count == 0 ? following : new(following.LogEntries, [.. ticks, .. following.Events]);
    }
}
