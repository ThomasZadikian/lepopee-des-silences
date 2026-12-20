using Leds.Player.Application.Players.SpendCurrency;
using Leds.Player.Domain.Players;

namespace Leds.Player.Application.Abstractions;

public interface IPalaceShardPurchaseDebitStore
{
    Task<SpendCurrencyOnceResult> SpendOnceAsync(
        PlayerId playerId, Guid purchaseId, int amount, DateTimeOffset now, CancellationToken cancellationToken);
}
