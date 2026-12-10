using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.ChangeRunEquipment;

internal static class PalaceEquipmentUpgrade
{
    private const string StarterPrefix = "item.palace-starter.";
    public const string MaterialKey = RunItem.PalaceForgeShardKey;
    private static readonly string[] TierSuffixes = ["", ".uncommon", ".rare", ".epic", ".legendary"];

    public static string NextKey(RunItem item)
    {
        if (!item.DefinitionKey.StartsWith(StarterPrefix, StringComparison.Ordinal)
            || item.Origin?.Kind != RunItemOriginKind.Starter)
            throw new ConflictException("Seules les pièces du set de départ du Palais peuvent être améliorées.");

        var tier = (int)item.Rarity;
        if (tier is < 0 or >= 4)
            throw new ConflictException("Cette pièce est déjà de rareté légendaire.");
        var family = item.DefinitionKey;
        if (tier > 0)
        {
            var suffix = TierSuffixes[tier];
            if (!family.EndsWith(suffix, StringComparison.Ordinal))
                throw new ConflictException("La rareté de cette pièce ne correspond pas au catalogue.");
            family = family[..^suffix.Length];
        }
        return family + TierSuffixes[tier + 1];
    }

    public static RunItem CreateUpgrade(RunItem current, CatalogItemDefinitionSnapshot definition)
    {
        var rarity = CatalogRunItemMapper.MapRarity(definition.Rarity);
        if (definition.FlavorTag != "HallStarter" || definition.IsPermanentEligible
            || (int)rarity != (int)current.Rarity + 1 || definition.Category != current.Category)
            throw new ConflictException("Le prochain palier de cette pièce n’est pas publié.");
        return RunItem.Rehydrate(current.Id, definition.Key, definition.DisplayName, definition.Description,
            current.Type, rarity, 1, current.EffectType, current.EffectAmount, current.CreatedAtUtc,
            definitionVersion: definition.Version, narrativeText: definition.NarrativeText,
            category: definition.Category, usageMode: definition.UsageMode, lifecycle: definition.Lifecycle,
            maxStack: definition.MaxStack, isUsableInCombat: definition.IsUsableInCombat,
            isUsableOutsideCombat: definition.IsUsableOutsideCombat,
            sourceRewardOptionId: current.SourceRewardOptionId,
            tacticalRange: definition.TacticalRange, tacticalAreaShape: definition.TacticalAreaShape,
            requiresLineOfSight: definition.RequiresLineOfSight, origin: current.Origin);
    }
}
