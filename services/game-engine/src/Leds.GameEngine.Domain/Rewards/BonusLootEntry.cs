namespace Leds.GameEngine.Domain.Rewards;

/// <summary>A guaranteed grant already applied, with its placement at the time of victory.</summary>
public sealed record BonusLootEntry(
    string ItemKey, string ItemDisplayName, string Rarity, int InBag, int OnGround,
    string? SourceEnemyDisplayName);
