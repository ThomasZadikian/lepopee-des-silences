using FluentAssertions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.UnitTests.Combats;

public sealed class CampaignHallScalingTests
{
    [Theory]
    [InlineData(0, 155)]
    [InlineData(1, 158)]
    [InlineData(5, 171)]
    [InlineData(9, 183)]
    [InlineData(50, 310)]
    public void RoomDepthMultipliesStatsAfterTalentAndRarityAreAdded(int completedRooms, int expected)
    {
        // Rare (+25%) plus three talents (+30%) makes 155 before room progression.
        var build = new CampaignEnemyBuild(100, 0, [], new(5, 3, false, "Fixture", SideBattleRank.Front, []));
        var enemy = new CombatEncounterDraftEnemy("enemy.fixture", "Fixture", "", "Guard", 1, 1, 5, [], [], [],
            "Neutral", AttackPower: 100, Defense: 100, Rarity: "Rare", CampaignBuild: build);
        var draft = new CombatEncounterDraft(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Threshold", completedRooms,
            1, "Combat", [enemy], [new("player.self", "Porteur", "Protagonist", [], "Neutral",
                IsProtagonist: true, CharacterInstanceId: Guid.NewGuid())],
            RoomKey: Room.HallCatalogKey, CompletedRooms: completedRooms);
        var result = new CombatFactory().BuildRoster(CombatId.New(), draft).Enemies.Single();
        result.MaxVitality.Should().Be(expected);
        result.EffectiveAttackPower.Should().Be(expected);
        result.EffectiveDefense.Should().Be(expected);
        // Spawning twice from the same authoritative room index must not compound.
        new CombatFactory().BuildRoster(CombatId.New(), draft).Enemies.Single().MaxVitality.Should().Be(expected);
    }

    [Fact]
    public void RoomFactorRoundsOnlyAfterBothFactorsForEveryStartingStat()
    {
        // Level 7 + Rare = 1.85, room 10 = 1.18. Base 23 × 2.183 = 50.209,
        // not 51 (which would result from rounding 42.55 before the room factor).
        var enemy = Combatant.CreateEnemy("e", "Fixture", "Guard", 100, attackPower: 23, defense: 23,
            focus: 23, speed: 23, magicAttack: 23, magicDefense: 23, startingEvasion: 23,
            startingGuard: 23, mana: 23, rarity: "Rare",
            talents: new CombatTalentProgression(5, 5, finalUnlocked: true), roomStatBonusPercent: 18);
        enemy.MaxVitality.Should().Be(218);
        enemy.CurrentVitality.Should().Be(218);
        enemy.EffectiveAttackPower.Should().Be(50);
        enemy.EffectiveDefense.Should().Be(50);
        enemy.EffectiveMagicAttack.Should().Be(50);
        enemy.EffectiveMagicDefense.Should().Be(50);
        enemy.EffectiveSpeed.Should().Be(50);
        enemy.EffectiveFocus.Should().Be(50);
        enemy.EffectiveEvasion.Should().Be(50);
        enemy.BaseGuard.Should().Be(50);
        enemy.Guard.Should().Be(50);
        enemy.MaxMana.Should().Be(50);
        enemy.Mana.Should().Be(50);
    }
}
