using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Domain.Rewards;

/// <summary>One persistent Palace-currency award per defeated opposing combatant.</summary>
public static class CombatPalaceShardPayout
{
    private const int RollStep = 12_500;

    public static int Calculate(string seed, Guid runId, IReadOnlyCollection<Combatant> enemies) =>
        enemies.Where(enemy => enemy.Side == CombatantSide.Enemy && enemy.IsDefeated)
            .DistinctBy(enemy => enemy.Id)
            .Sum(enemy => Roll(seed, runId, enemy));

    private static int Roll(string seed, Guid runId, Combatant enemy)
    {
        var (min, max) = enemy.Rarity?.Trim().ToLowerInvariant() switch
        {
            "uncommon" => (6, 9),
            "rare" => (11, 15),
            "epic" => (17, 22),
            "legendary" or "chromatic" => (30, 30),
            _ => (2, 5), // Unranked older enemies follow the common tier.
        };

        // Enemy identity is persisted in the active combat. Roster order, reload
        // and a repeated victory calculation cannot reroll the payout.
        var sample = DeterministicSampler.NextUnitInterval(seed, runId, enemy.Id.Value, RollStep);
        return min + Math.Min(max - min, (int)(sample * (max - min + 1)));
    }
}
