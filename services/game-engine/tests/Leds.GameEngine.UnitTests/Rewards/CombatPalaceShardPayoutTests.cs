using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rewards;

namespace Leds.GameEngine.UnitTests.Rewards;

public sealed class CombatPalaceShardPayoutTests
{
    [Theory]
    [InlineData("Common", 2, 5)]
    [InlineData("Uncommon", 6, 9)]
    [InlineData("Rare", 11, 15)]
    [InlineData("Epic", 17, 22)]
    [InlineData("Legendary", 30, 30)]
    [InlineData("Chromatic", 30, 30)]
    [InlineData(null, 2, 5)]
    public void DefeatedEnemyUsesItsActualRarityAndTheWholeInclusiveRange(string? rarity, int min, int max)
    {
        var enemy = Enemy(rarity);
        var runId = Guid.NewGuid();
        var payouts = Enumerable.Range(0, 1000)
            .Select(i => CombatPalaceShardPayout.Calculate("seed" + i, runId, [enemy])).Distinct().ToArray();
        payouts.Should().BeEquivalentTo(Enumerable.Range(min, max - min + 1));
    }

    [Fact]
    public void IdenticalSpeciesAreCountedIndividuallyButOnlyWhenDefeated()
    {
        var runId = Guid.NewGuid();
        var first = Enemy("Legendary");
        var second = Enemy("Legendary");
        var living = Enemy("Epic", defeated: false);
        var common = Enemy("Common");

        var payout = CombatPalaceShardPayout.Calculate("seed", runId, [first, second, living, common, first]);

        payout.Should().Be(60 + CombatPalaceShardPayout.Calculate("seed", runId, [common]));
        CombatPalaceShardPayout.Calculate("seed", runId, [living, common, second, first]).Should().Be(payout);
    }

    private static Combatant Enemy(string? rarity, bool defeated = true)
    {
        var enemy = Combatant.CreateEnemy("same.species", "Enemy", "Guard", 80, [], rarity: rarity);
        if (defeated) enemy.ApplyVitalityDamage(enemy.CurrentVitality);
        return enemy;
    }
}
