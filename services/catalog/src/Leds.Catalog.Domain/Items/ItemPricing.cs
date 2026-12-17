namespace Leds.Catalog.Domain.Items;

public static class ItemPricing
{
    public static int ForRarity(ItemRarity rarity) => rarity switch
    {
        ItemRarity.Common => 150,
        ItemRarity.Uncommon => 250,
        ItemRarity.Rare => 350,
        ItemRarity.Epic => 500,
        ItemRarity.Legendary => 750,
        ItemRarity.Unique => 1000,
        ItemRarity.Chromatic => 0, // These authored rewards and forge outcomes are never shop stock.
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown item rarity.")
    };

    public static int ForRarity(string rarity)
        => ForRarity(Enum.Parse<ItemRarity>(rarity, ignoreCase: true));
}
