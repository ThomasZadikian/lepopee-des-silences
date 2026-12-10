using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using RewardTypeCode = Leds.GameEngine.Domain.Rewards.RewardType;

namespace Leds.GameEngine.Application.Rewards.Dtos;

public sealed record RewardOfferDto(
    Guid Id,
    string Source,
    string State,
    IReadOnlyCollection<RewardChoiceDto> Choices,
    Guid? SelectedChoiceId,
    CombatScalingDto? CombatScaling,
    IReadOnlyCollection<DefeatedEnemySummaryDto> DefeatedEnemies,
    IReadOnlyCollection<BonusLootEntryDto> BonusLoot)
{
    public static RewardOfferDto FromDomain(RewardOffer offer)
    {
        return new RewardOfferDto(
            offer.Id.Value,
            offer.Source.ToString(),
            offer.State.ToString(),
            offer.Choices.Select(RewardChoiceDto.FromDomain).ToArray(),
            offer.SelectedChoiceId?.Value,
            offer.CombatScaling is { } s ? CombatScalingDto.FromDomain(s) : null,
            offer.DefeatedEnemies.Select(DefeatedEnemySummaryDto.FromDomain).ToArray(),
            offer.BonusLoot.Select(BonusLootEntryDto.FromDomain).ToArray());
    }
}

public sealed record BonusLootEntryDto(
    string ItemKey, string ItemDisplayName, string Rarity, int InBag, int OnGround,
    string? SourceEnemyDisplayName)
{
    public static BonusLootEntryDto FromDomain(BonusLootEntry entry) =>
        new(entry.ItemKey, entry.ItemDisplayName, entry.Rarity, entry.InBag, entry.OnGround,
            entry.SourceEnemyDisplayName);
}

public sealed record DefeatedEnemyLootEntryDto(
    string ItemKey,
    string ItemDisplayName,
    string Rarity,
    int DropPercent)
{
    public static DefeatedEnemyLootEntryDto FromDomain(DefeatedEnemyLootEntry entry) =>
        new(entry.ItemKey, entry.ItemDisplayName, entry.Rarity, entry.DropPercent);
}

public sealed record DefeatedEnemySummaryDto(
    string EnemyKey,
    string DisplayName,
    string Description,
    int Count,
    IReadOnlyCollection<DefeatedEnemyLootEntryDto> LootEntries)
{
    public static DefeatedEnemySummaryDto FromDomain(DefeatedEnemySummary summary) =>
        new(
            summary.EnemyKey,
            summary.DisplayName,
            summary.Description,
            summary.Count,
            summary.LootEntries.Select(DefeatedEnemyLootEntryDto.FromDomain).ToArray());
}

public sealed record RewardChoiceDto(
    Guid Id,
    string RewardType,
    string Label,
    string Description,
    string PayloadKey,
    string? SourceEnemyDisplayName,
    int PalaceShardCost = 0,
    int HimLitShardCost = 0,
    string? Rarity = null)
{
    public static RewardChoiceDto FromDomain(RewardChoice choice)
    {
        return new RewardChoiceDto(
            choice.Id.Value,
            choice.RewardType.ToString(),
            choice.Label,
            choice.Description,
            choice.PayloadKey,
            choice.SourceEnemyDisplayName,
            choice.PalaceShardCost,
            choice.HimLitShardCost,
            ResolveItemRarity(choice));
    }

    private static string? ResolveItemRarity(RewardChoice choice)
    {
        if (choice.RewardType != RewardTypeCode.TemporaryItem)
            return null;

        var parts = choice.PayloadKey.Split(':', StringSplitOptions.TrimEntries);
        if (parts.Length < 8 || parts[0] != "item")
            return null;

        // The last four fields are type, rarity, effect, amount. Descriptions can
        // contain colons, so fixed positions from the start would mislabel an item.
        var rarityCode = parts[^3];
        return Enum.GetNames<RunItemRarity>().FirstOrDefault(name =>
            string.Equals(name, rarityCode, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>
/// Exposes the combat risk-scaling metadata attached to a combat reward offer.
/// Useful for future item-generation pipelines and for test assertions.
/// </summary>
public sealed record CombatScalingDto(
    string CombatTier,
    string RiskTier,
    double DifficultyMultiplier,
    double LootMultiplier,
    double ReputationMultiplier,
    int EclatsBaseAmount)
{
    public static CombatScalingDto FromDomain(CombatRiskProfile profile) =>
        new(
            profile.Tier.ToString(),
            profile.RiskTier.ToString(),
            profile.DifficultyMultiplier,
            profile.LootMultiplier,
            profile.ReputationMultiplier,
            profile.EclatsBaseAmount);
}