using FluentAssertions;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;

namespace Leds.GameEngine.UnitTests.Combats.EncounterDrafts;

public sealed class CampaignRoomRarityTests
{
    [Fact]
    public void HighGradeRollIsPerRoomRegardlessOfEncounterSize()
    {
        const int roomCount = 5000;
        var legendary = 0;
        var all = new HashSet<string>();
        for (var i = 0; i < roomCount; i++)
        {
            var room = new Guid(i, 0, 0, new byte[8]);
            var solo = CampaignRoomRarity.Assign("seed", Guid.Empty, room, 1);
            var duo = CampaignRoomRarity.Assign("seed", Guid.Empty, room, 2);
            var trio = CampaignRoomRarity.Assign("seed", Guid.Empty, room, 3);

            all.Add(solo[0]);
            trio.Should().BeEquivalentTo(CampaignRoomRarity.Assign("seed", Guid.Empty, room, 3),
                options => options.WithStrictOrdering());
            trio.Should().Contain(solo[0]);
            duo.Should().Contain(solo[0]);
            var expected = solo[0] == "Legendary" ? 1 : 0;
            duo.Count(rarity => rarity == "Legendary").Should().Be(expected);
            trio.Count(rarity => rarity == "Legendary").Should().Be(expected);
            legendary += expected;
        }

        all.Should().BeEquivalentTo(["Common", "Uncommon", "Rare", "Epic", "Legendary"]);
        (legendary / (double)roomCount).Should().BeInRange(.08, .10);
    }

    [Fact]
    public void EmptyRosterDoesNotRoll()
        => CampaignRoomRarity.Assign("seed", Guid.Empty, Guid.Empty, 0).Should().BeEmpty();
}
