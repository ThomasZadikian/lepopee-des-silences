using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;

/// <summary>Assigns individual rarities without multiplying the Legendary chance by enemy count.</summary>
public static class CampaignRoomRarity
{
    private static readonly string[] Rarities = ["Common", "Uncommon", "Rare", "Epic", "Legendary"];

    public static string[] Assign(string seed, Guid runId, Guid roomId, int count)
    {
        if (count < 1) return [];
        // Seeded by the room, not the node: crossing or reopening a combat cannot reroll the ceiling.
        decimal Sample(int offset) => DeterministicSampler.NextUnitInterval(seed, runId, roomId, 8100 + offset);
        var ceiling = Grade(Sample(0));
        var highlightedSlot = Math.Min(count - 1, (int)(Sample(1) * count));
        return Enumerable.Range(0, count).Select(i => Rarities[i == highlightedSlot
            ? ceiling
            : Math.Min(Math.Min(ceiling, 3), Grade(Sample(2 + i)))])
            .ToArray();
    }

    public static int Priority(string rarity) => Array.IndexOf(Rarities, rarity);

    private static int Grade(decimal roll) => roll switch
    {
        < .09m => 4,
        < .19m => 3,
        < .35m => 2,
        < .60m => 1,
        _ => 0,
    };
}
