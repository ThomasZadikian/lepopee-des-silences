using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;

/// <summary>One independent, stable rarity roll per enemy slot of a campaign node.</summary>
public static class CampaignRoomRarity
{
    private const int StreamStart = 8100;
    private static readonly string[] Rarities = ["Common", "Uncommon", "Rare", "Epic", "Legendary", Combatant.ChromaticRarity];

    public static string[] Assign(string seed, Guid runId, Guid nodeId, int count) =>
        count < 1 ? [] : Enumerable.Range(0, count)
            .Select(slot => Rarities[Grade(DeterministicSampler.NextUnitInterval(seed, runId, nodeId, StreamStart + slot))])
            .ToArray();

    public static int Priority(string rarity) => Array.IndexOf(Rarities, rarity);

    private static int Grade(decimal roll) => roll switch
    {
        < .001m => 5, // 0.1% Chromatic
        < .013m => 4, // 1.2% Legendary
        < .043m => 3, // 3% Epic
        < .133m => 2, // 9% Rare
        < .353m => 1, // 22% Uncommon
        _ => 0,       // 64.7% Common
    };
}
