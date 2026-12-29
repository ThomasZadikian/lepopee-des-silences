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
            .Select(slot => CombatEncounterRarity.Grade(DeterministicSampler.NextUnitInterval(seed, runId, nodeId, StreamStart + slot)))
            .ToArray();

    public static int Priority(string rarity) => Array.IndexOf(Rarities, rarity);

}
