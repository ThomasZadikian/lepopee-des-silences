using FluentAssertions;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;

namespace Leds.GameEngine.UnitTests.Combats.EncounterDrafts;

public sealed class CampaignRoomRarityTests
{
    [Fact]
    public void EachInstanceRollsTheApprovedOddsAndNodePreviewsCannotReroll()
    {
        const int nodeCount = 20_000;
        var counts = new Dictionary<string, int>();
        var multipleLegendary = 0;
        var variedNodes = 0;
        for (var i = 0; i < nodeCount; i++)
        {
            var node = new Guid(i, 0, 0, new byte[8]);
            var trio = CampaignRoomRarity.Assign("seed", Guid.Empty, node, 3);
            foreach (var rarity in trio)
                counts[rarity] = counts.GetValueOrDefault(rarity) + 1;
            if (trio.Distinct().Count() > 1)
                variedNodes++;
            if (trio.Count(rarity => rarity == "Legendary") >= 2)
                multipleLegendary++;

            if (i >= 20) continue;
            // Each slot has a stable independent roll: doubling the roster does
            // not alter the previous slots, and new node IDs use different rolls.
            trio.Should().Equal(CampaignRoomRarity.Assign("seed", Guid.Empty, node, 3));
            trio.Take(2).Should().Equal(CampaignRoomRarity.Assign("seed", Guid.Empty, node, 2));
            trio.Take(1).Should().Equal(CampaignRoomRarity.Assign("seed", Guid.Empty, node, 1));
        }

        variedNodes.Should().BeGreaterThan(nodeCount / 2);
        multipleLegendary.Should().BeGreaterThan(0);
        counts.Keys.Should().BeEquivalentTo(["Common", "Uncommon", "Rare", "Epic", "Legendary", "Chromatic"]);

        var expected = new (string Rarity, double Chance, double Tolerance)[]
        {
            ("Common", .647, .01), ("Uncommon", .22, .01), ("Rare", .09, .005),
            ("Epic", .03, .003), ("Legendary", .012, .002), ("Chromatic", .001, .0005),
        };
        foreach (var (rarity, chance, tolerance) in expected)
            (counts[rarity] / (3d * nodeCount)).Should().BeApproximately(chance, tolerance, rarity);
        CampaignRoomRarity.Priority("Chromatic").Should().BeGreaterThan(CampaignRoomRarity.Priority("Legendary"));
    }

    [Fact]
    public void EmptyRosterDoesNotRoll()
        => CampaignRoomRarity.Assign("seed", Guid.Empty, Guid.Empty, 0).Should().BeEmpty();
}
