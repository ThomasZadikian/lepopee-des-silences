using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Runs;

public sealed class RunItem
{
    public const int CanonicalConsumableStackLimit = 20;
    public const string PalaceForgeShardKey = "item.palace-forge-shard";
    public const int PalaceForgeShardStackLimit = 100;
    public const string PalaceChromaticShardKey = "item.palace-chromatic-shard";

    private RunItem(
        RunItemId id,
        string definitionKey,
        string displayName,
        string description,
        RunItemType type,
        RunItemRarity rarity,
        int quantity,
        RunItemEffectType effectType,
        int effectAmount,
        DateTime createdAtUtc,
        string? definitionVersion,
        string? narrativeText,
        string? category,
        string? usageMode,
        string? lifecycle,
        int? maxStack,
        string? effectSummary,
        bool? isUsableInCombat,
        bool? isUsableOutsideCombat,
        Guid? sourceRewardOptionId,
        bool isContainer,
        int? containerCapacity,
        bool isLiquid,
        string? containedLiquidDefinitionKey,
        int tacticalRange,
        string tacticalAreaShape,
        bool requiresLineOfSight,
        Guid? groundRoomId)
    {
        Id = id;
        DefinitionKey = definitionKey;
        DefinitionVersion = definitionVersion;
        DisplayName = displayName;
        Description = description;
        NarrativeText = narrativeText;
        Type = type;
        Rarity = rarity;
        Category = category;
        UsageMode = usageMode;
        Lifecycle = lifecycle;
        Quantity = quantity;
        MaxStack = maxStack;
        EffectType = effectType;
        EffectAmount = effectAmount;
        EffectSummary = effectSummary;
        IsUsableInCombat = type != RunItemType.Grimoire && (isUsableInCombat ?? IsCombatEffect(effectType));
        IsUsableOutsideCombat = type != RunItemType.Grimoire && (isUsableOutsideCombat ?? true);
        SourceRewardOptionId = sourceRewardOptionId;
        CreatedAtUtc = createdAtUtc;
        IsContainer = isContainer;
        ContainerCapacity = containerCapacity;
        IsLiquid = isLiquid;
        ContainedLiquidDefinitionKey = containedLiquidDefinitionKey;
        TacticalRange = Math.Max(0, tacticalRange);
        TacticalAreaShape = string.IsNullOrWhiteSpace(tacticalAreaShape)
            ? "Single"
            : tacticalAreaShape.Trim();
        RequiresLineOfSight = requiresLineOfSight;
        GroundRoomId = groundRoomId;
    }

    public RunItemId Id { get; }
    public string DefinitionKey { get; }
    public string? DefinitionVersion { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public string? NarrativeText { get; }
    public RunItemType Type { get; }
    public RunItemRarity Rarity { get; }
    public string? Category { get; }
    public string? UsageMode { get; }
    public string? Lifecycle { get; }
    public int Quantity { get; private set; }
    public int? MaxStack { get; }
    public int EffectiveMaxStack => IsStackableType(Type)
        ? Math.Clamp(MaxStack ?? StackLimit, 1, StackLimit)
        : 1;
    private int StackLimit => Type == RunItemType.Consumable && DefinitionKey == PalaceForgeShardKey
        ? PalaceForgeShardStackLimit : CanonicalConsumableStackLimit;
    public RunItemEffectType EffectType { get; }
    public int EffectAmount { get; }
    public string? EffectSummary { get; }
    public bool IsUsableInCombat { get; }
    public bool IsUsableOutsideCombat { get; }
    public Guid? SourceRewardOptionId { get; }
    public RunItemOrigin? Origin { get; private set; }

    /// <summary>Assign once at acquisition; moving/equipping an item does not change provenance.</summary>
    internal void RecordOrigin(RunItemOrigin origin) => Origin ??= origin;

    internal void MergeStack(RunItem incoming)
    {
        AddQuantity(incoming.Quantity);
        if (Origin?.Kind == RunItemOriginKind.Mixed || incoming.Origin?.Kind == RunItemOriginKind.Mixed)
            Origin = new RunItemOrigin(RunItemOriginKind.Mixed);
        else if (Origin is null || incoming.Origin is null)
            Origin = null;
        else if (Origin != incoming.Origin)
            Origin = new RunItemOrigin(RunItemOriginKind.Mixed);
    }
    public DateTime CreatedAtUtc { get; }
    public bool IsContainer { get; }
    public int? ContainerCapacity { get; }
    public bool IsLiquid { get; }
    public string? ContainedLiquidDefinitionKey { get; private set; }
    public int TacticalRange { get; }
    public string TacticalAreaShape { get; }
    public bool RequiresLineOfSight { get; }
    public Guid? GroundRoomId { get; private set; }
    public bool IsOnGround => GroundRoomId.HasValue;

    public static RunItem Create(
        string definitionKey,
        string displayName,
        string description,
        RunItemType type,
        RunItemRarity rarity,
        int quantity,
        RunItemEffectType effectType,
        int effectAmount,
        bool isContainer = false,
        int? containerCapacity = null,
        bool isLiquid = false,
        string? definitionVersion = null,
        string? narrativeText = null,
        string? category = null,
        string? usageMode = null,
        string? lifecycle = null,
        int? maxStack = null,
        bool? isUsableInCombat = null,
        bool? isUsableOutsideCombat = null,
        Guid? sourceRewardOptionId = null,
        int tacticalRange = 4,
        string tacticalAreaShape = "Single",
        bool requiresLineOfSight = false)
    {
        if (string.IsNullOrWhiteSpace(definitionKey))
            throw new DomainException("Item definition key is required.");
        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("Item display name is required.");
        if (quantity <= 0)
            throw new DomainException("Item quantity must be positive.");

        return new RunItem(
            RunItemId.New(),
            definitionKey.Trim(),
            displayName.Trim(),
            description?.Trim() ?? string.Empty,
            type,
            rarity,
            quantity,
            effectType,
            effectAmount,
            DateTime.UtcNow,
            definitionVersion: definitionVersion,
            narrativeText: narrativeText,
            category: category,
            usageMode: usageMode,
            lifecycle: lifecycle,
            maxStack: maxStack,
            effectSummary: null,
            isUsableInCombat: isUsableInCombat,
            isUsableOutsideCombat: isUsableOutsideCombat,
            sourceRewardOptionId: sourceRewardOptionId,
            isContainer: isContainer,
            containerCapacity: containerCapacity,
            isLiquid: isLiquid,
            containedLiquidDefinitionKey: null,
            tacticalRange: tacticalRange,
            tacticalAreaShape: tacticalAreaShape,
            requiresLineOfSight: requiresLineOfSight,
            groundRoomId: null);
    }

    public static RunItem Rehydrate(
        RunItemId id,
        string definitionKey,
        string displayName,
        string description,
        RunItemType type,
        RunItemRarity rarity,
        int quantity,
        RunItemEffectType effectType,
        int effectAmount,
        DateTime createdAtUtc,
        string? definitionVersion = null,
        string? narrativeText = null,
        string? category = null,
        string? usageMode = null,
        string? lifecycle = null,
        int? maxStack = null,
        string? effectSummary = null,
        bool? isUsableInCombat = null,
        bool? isUsableOutsideCombat = null,
        Guid? sourceRewardOptionId = null,
        bool isContainer = false,
        int? containerCapacity = null,
        bool isLiquid = false,
        string? containedLiquidDefinitionKey = null,
        int tacticalRange = 1,
        string tacticalAreaShape = "Single",
        bool requiresLineOfSight = false,
        Guid? groundRoomId = null,
        RunItemOrigin? origin = null)
    {
        return new RunItem(
            id, definitionKey, displayName, description,
            type, rarity, quantity, effectType, effectAmount, createdAtUtc,
            definitionVersion, narrativeText, category, usageMode, lifecycle,
            maxStack, effectSummary, isUsableInCombat, isUsableOutsideCombat,
            sourceRewardOptionId, isContainer, containerCapacity, isLiquid, containedLiquidDefinitionKey,
            tacticalRange, tacticalAreaShape, requiresLineOfSight,
            groundRoomId) { Origin = origin };
    }

    public bool IsPalaceWardrobeEquipment => Type is RunItemType.Equipment or RunItemType.Weapon
        || Type == RunItemType.Relic && string.Equals(UsageMode, "Equip", StringComparison.OrdinalIgnoreCase);

    public RunItem CopyForNextTraversal()
    {
        if (IsOnGround || !IsPalaceWardrobeEquipment)
            throw new DomainException("Only owned equipment can carry forward to a new traversal.");

        return Rehydrate(RunItemId.New(), DefinitionKey, DisplayName, Description, Type, Rarity, Quantity,
            EffectType, EffectAmount, CreatedAtUtc, DefinitionVersion, NarrativeText, Category, UsageMode,
            Lifecycle, MaxStack, EffectSummary, IsUsableInCombat, IsUsableOutsideCombat,
            isContainer: IsContainer, containerCapacity: ContainerCapacity, isLiquid: IsLiquid,
            containedLiquidDefinitionKey: ContainedLiquidDefinitionKey, tacticalRange: TacticalRange,
            tacticalAreaShape: TacticalAreaShape, requiresLineOfSight: RequiresLineOfSight, origin: Origin);
    }

    public void AddQuantity(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Quantity to add must be positive.");

        if (!CanAddQuantity(amount))
            throw new DomainException(
                $"Item '{DefinitionKey}' cannot exceed its stack limit of {EffectiveMaxStack}.");

        Quantity += amount;
    }

    public bool CanAddQuantity(int amount)
        => amount > 0 && Quantity <= EffectiveMaxStack - amount;

    public void ConsumeOne()
    {
        if (!IsConsumableType(Type))
            throw new DomainException(
                $"Item '{DefinitionKey}' is not consumable and cannot be used from inventory.");

        if (Quantity <= 0)
            throw new DomainException(
                $"Item '{DefinitionKey}' has no remaining uses.");

        Quantity--;
    }

    public void PourLiquidInto(string liquidDefinitionKey)
    {
        if (!IsContainer)
            throw new DomainException($"Item '{DefinitionKey}' is not a container and cannot hold a liquid.");
        if (string.IsNullOrWhiteSpace(liquidDefinitionKey))
            throw new DomainException("Liquid definition key is required.");
        if (ContainedLiquidDefinitionKey is not null)
            throw new DomainException($"Item '{DefinitionKey}' already holds a liquid — empty it first.");

        ContainedLiquidDefinitionKey = liquidDefinitionKey.Trim();
    }

    public void EmptyContents()
    {
        if (!IsContainer)
            throw new DomainException($"Item '{DefinitionKey}' is not a container.");
        if (ContainedLiquidDefinitionKey is null)
            throw new DomainException($"Item '{DefinitionKey}' is already empty.");

        ContainedLiquidDefinitionKey = null;
    }

    public bool IsBattleItem => EffectType is
      RunItemEffectType.Heal
      or RunItemEffectType.ManaRestore
      or RunItemEffectType.ChargeRestore
      or RunItemEffectType.HealAndManaRestoreFlat
      or RunItemEffectType.HealAndManaRestorePercent
      or RunItemEffectType.HealPercent
      or RunItemEffectType.ConditionalHealOrPoison
      or RunItemEffectType.HealPercentAndCleanseDot
      or RunItemEffectType.HealPercentAndSilence
      or RunItemEffectType.RevivePercent
      or RunItemEffectType.HealPercentAndEvasion
      or RunItemEffectType.AttackPowerBuff
      or RunItemEffectType.MagicDamageReductionBuff
      or RunItemEffectType.Blind
      or RunItemEffectType.Poison
      or RunItemEffectType.Dazzled;

    public bool CanTargetCompanionOutsideCombat => !IsGroupHeal && EffectType is
        RunItemEffectType.Heal or RunItemEffectType.ManaRestore
        or RunItemEffectType.HealAndManaRestoreFlat
      or RunItemEffectType.HealAndManaRestorePercent or RunItemEffectType.HealPercent
        or RunItemEffectType.ConditionalHealOrPoison or RunItemEffectType.HealPercentAndCleanseDot
        or RunItemEffectType.HealPercentAndSilence or RunItemEffectType.HealPercentAndEvasion;

    public bool IsButlerTea => DefinitionKey == Combats.Tactical.TacticalCombat.ButlerTeaItem;

    public bool IsGroupHeal => DefinitionKey == EngravedStones.GreenKey && EffectType == RunItemEffectType.Heal;

    public string BattleTargetingType => IsButlerTea || IsGroupHeal ? "AllAllies" : EffectType == RunItemEffectType.RevivePercent
        ? "DefeatedAlly"
        : EffectType is RunItemEffectType.Blind or RunItemEffectType.Dazzled ? "SingleEnemy"
        : EffectType == RunItemEffectType.Poison ? "SingleAny" : "SingleAlly";

    public bool IsUsable =>
        IsConsumableType(Type)
        && Quantity > 0
        && IsBattleItem;

    public bool CanConsumeInCombat =>
        IsConsumableType(Type) && Quantity > 0 && !IsOnGround && IsUsableInCombat && IsCombatEffect(EffectType);

    public void PlaceOnGround(Guid roomId)
    {
        if (roomId == Guid.Empty)
            throw new DomainException("Ground item room is required.");

        GroundRoomId = roomId;
    }

    public void CollectFromGround()
    {
        GroundRoomId = null;
    }

    private static bool IsStackableType(RunItemType type) => type is
        RunItemType.Consumable
        or RunItemType.Grimoire
        or RunItemType.WeatherInstrument
        or RunItemType.SkillEssence;

    private static bool IsConsumableType(RunItemType type) => IsStackableType(type);

    private static bool IsCombatEffect(RunItemEffectType effectType) => effectType is
        RunItemEffectType.Heal
        or RunItemEffectType.Guard
        or RunItemEffectType.ManaRestore
        or RunItemEffectType.ChargeRestore
        or RunItemEffectType.HealAndManaRestoreFlat
      or RunItemEffectType.HealAndManaRestorePercent
        or RunItemEffectType.HealPercent
        or RunItemEffectType.ConditionalHealOrPoison
        or RunItemEffectType.HealPercentAndCleanseDot
        or RunItemEffectType.HealPercentAndSilence
        or RunItemEffectType.RevivePercent
        or RunItemEffectType.HealPercentAndEvasion
      or RunItemEffectType.AttackPowerBuff
      or RunItemEffectType.MagicDamageReductionBuff
      or RunItemEffectType.Blind
      or RunItemEffectType.Poison
      or RunItemEffectType.Dazzled;
}
