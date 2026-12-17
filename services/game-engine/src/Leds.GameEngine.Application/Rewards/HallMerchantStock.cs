using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Rewards;

/// <summary>Filters old Hall offers as well as today's stock, without rewriting saved offers.</summary>
public static class HallMerchantStock
{
    public const string ItemKey = TacticalCombat.ButlerTeaItem;

    public static bool IsRetiredPurchase(Run run, RewardOffer offer, RewardChoice choice) =>
        run.CurrentRoom.IsEntranceHall
        && MerchantTrade.IsMerchant(offer)
        && choice.RewardType == RewardType.TemporaryItem
        && !choice.PayloadKey.StartsWith($"item:{ItemKey}:", StringComparison.OrdinalIgnoreCase);
}
