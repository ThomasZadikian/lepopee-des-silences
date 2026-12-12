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
    [InlineData(1, 157)]
    [InlineData(5, 165)]
    [InlineData(9, 173)]
    [InlineData(50, 255)]
    public void RoomDepthAddsTwoPercentagePointsPerCompletedRoom(int completedRooms, int expected)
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
}
