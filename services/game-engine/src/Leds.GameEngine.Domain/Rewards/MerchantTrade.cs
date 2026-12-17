using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Domain.Rewards;

public static class MerchantTrade
{
    public const string Exit = "decline:merchant";

    public static bool IsMerchant(RewardOffer offer) => offer.Source is RewardSource.NodeEvent or RewardSource.EntranceMerchant
        && offer.Choices.Any(choice => choice.RewardType == RewardType.Decline && choice.PayloadKey == Exit);

    public static int SalePrice(RunItem item) =>
        item is { Type: RunItemType.Consumable, Lifecycle: "RuntimeRunOnly", Quantity: > 0,
            IsOnGround: false, IsContainer: false, IsLiquid: false }
        && (item.IsUsableInCombat || item.IsUsableOutsideCombat)
        && item.DefinitionKey is not (RunItem.PalaceForgeShardKey or RunItem.PalaceChromaticShardKey)
        && item.Rarity != RunItemRarity.Chromatic
            ? ItemPricing.ForRarity(item.Rarity.ToString()) / 10
            : 0;
}
