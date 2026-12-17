using System.Security.Cryptography;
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

    private const int SecondaryBonus = 5;
    private static readonly string[] SecondaryStats = ["AttackPower", "Defense", "MagicAttack", "MagicDefense"];

    public static void Validate(RunItem item)
    {
        if (!item.DefinitionKey.StartsWith(StarterPrefix, StringComparison.Ordinal)
            || item.Origin?.Kind != RunItemOriginKind.Starter)
            throw new ConflictException("Seules les pièces du set de départ du Palais peuvent être améliorées.");

        if (item.Rarity == RunItemRarity.Chromatic)
            throw new ConflictException("Cette pièce est déjà chromatique.");
    }

    public static string Material(RunItem item) => item.Rarity == RunItemRarity.Legendary
        ? RunItem.PalaceChromaticShardKey : MaterialKey;

    public static string NextKey(RunItem item, CatalogItemDefinitionSnapshot? currentDefinition = null)
    {
        Validate(item);
        var tier = (int)item.Rarity;
        var family = item.DefinitionKey;
        if (tier > 0)
        {
            var suffix = TierSuffixes[tier];
            if (!family.EndsWith(suffix, StringComparison.Ordinal))
                throw new ConflictException("La rareté de cette pièce ne correspond pas au catalogue.");
            family = family[..^suffix.Length];
        }
        if (item.Rarity != RunItemRarity.Legendary)
            return family + TierSuffixes[tier + 1];

        if (currentDefinition is not { FlavorTag: "HallStarter", Rarity: "Legendary" }
            || currentDefinition.EquipmentEffects is not { Count: 1 } effects
            || effects.Single() is not { Kind: "StatBonus", StatKind: { } primaryStat })
            throw new ConflictException("La caractéristique principale de cette pièce n’est pas publiée.");

        var candidates = SecondaryStats.Where(stat => !string.Equals(stat, primaryStat, StringComparison.OrdinalIgnoreCase)).ToArray();
        // Keep a retry of the same item deterministic. The chosen catalog key is
        // persisted with the upgrade and survives all subsequent traversals.
        var roll = SHA256.HashData(item.Id.Value.ToByteArray());
        var index = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(roll) % (uint)candidates.Length;
        return family + ".chromatic." + candidates[index].ToLowerInvariant();
    }

    public static RunItem CreateUpgrade(RunItem current, CatalogItemDefinitionSnapshot definition,
        CatalogItemDefinitionSnapshot? previousDefinition = null)
    {
        var rarity = CatalogRunItemMapper.MapRarity(definition.Rarity);
        if (definition.FlavorTag != "HallStarter" || definition.IsPermanentEligible
            || (int)rarity != (int)current.Rarity + 1 || definition.Category != current.Category)
            throw new ConflictException("Le prochain palier de cette pièce n’est pas publié.");
        if (rarity == RunItemRarity.Chromatic)
        {
            var expectedKey = NextKey(current, previousDefinition);
            var expectedStat = SecondaryStats.Single(stat =>
                expectedKey.EndsWith("." + stat.ToLowerInvariant(), StringComparison.Ordinal));
            var previousEffects = previousDefinition?.EquipmentEffects ?? [];
            var nextEffects = definition.EquipmentEffects ?? [];
            if (definition.Key != expectedKey
                || !nextEffects.SequenceEqual(previousEffects.Append(
                    new CatalogItemEquipmentEffect("StatBonus", expectedStat, SecondaryBonus, null, null))))
                throw new ConflictException("La définition chromatique ne préserve pas les bonus de cette pièce.");
        }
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
