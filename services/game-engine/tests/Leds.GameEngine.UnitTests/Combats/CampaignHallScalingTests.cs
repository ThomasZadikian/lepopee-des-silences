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
    [InlineData(0, 205)]
    [InlineData(1, 209)]
    [InlineData(5, 226)]
    [InlineData(9, 242)]
    [InlineData(50, 410)]
    public void RoomDepthMultipliesStatsAfterTalentAndRarityAreAdded(int completedRooms, int expected)
    {
        // Rare (+75%) plus three talents (+30%) makes 205 before room progression.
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
        // Level 7 + Rare = 2.35, room 10 = 1.18. Base 13 × 2.773 = 36.049,
        // not 37 (which would result from rounding 30.55 before the room factor).
        var enemy = Combatant.CreateEnemy("e", "Fixture", "Guard", 100, attackPower: 13, defense: 13,
            focus: 13, speed: 13, magicAttack: 13, magicDefense: 13, startingEvasion: 13,
            startingGuard: 13, mana: 13, rarity: "Rare",
            talents: new CombatTalentProgression(5, 5, finalUnlocked: true), roomStatBonusPercent: 18);
        enemy.MaxVitality.Should().Be(277);
        enemy.CurrentVitality.Should().Be(277);
        enemy.EffectiveAttackPower.Should().Be(36);
        enemy.EffectiveDefense.Should().Be(36);
        enemy.EffectiveMagicAttack.Should().Be(36);
        enemy.EffectiveMagicDefense.Should().Be(36);
        enemy.EffectiveSpeed.Should().Be(36);
        enemy.EffectiveFocus.Should().Be(36);
        enemy.EffectiveEvasion.Should().Be(36);
        enemy.BaseGuard.Should().Be(36);
        enemy.Guard.Should().Be(36);
        enemy.MaxMana.Should().Be(36);
        enemy.Mana.Should().Be(36);
    }
}
