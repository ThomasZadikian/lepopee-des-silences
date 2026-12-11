namespace Leds.GameEngine.Domain.Rewards;

/// <summary>
/// Fixed price per item rarity tier, in Éclats du Palais. Mirrors
/// Leds.Catalog.Domain.Items.ItemPricing exactly (same fixed values) — duplicated
/// rather than shared because Catalog and game-engine are separate deployables;
/// keeping a small parallel table here avoids a cross-service dependency for a
/// handful of constants that only ever change together.
/// </summary>
public static class ItemPricing
{
    public static int ForRarity(string? rarity) =>
        rarity?.Trim().ToLowerInvariant() switch
        {
            "common" => 150,
            "uncommon" => 250,
            "rare" => 350,
            "epic" => 500,
            "legendary" => 750,
            "unique" => 1000,
            // Unknown/missing rarity (e.g. legacy reward template options authored
            // before ItemRarity existed) default to the Common tier price.
            _ => 150
        };
}
