using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Common.Exceptions;
using Leds.Player.Application.Players.SpendCurrency;
using Leds.Player.Domain.Players;
using Microsoft.EntityFrameworkCore;

namespace Leds.Player.Infrastructure.Persistence.Repositories;

public sealed class EfPalaceShardPurchaseDebitStore(PlayerDbContext context, IPlayerWalletTransaction walletTransaction)
    : IPalaceShardPurchaseDebitStore
{
    public Task<SpendCurrencyOnceResult> SpendOnceAsync(
        PlayerId playerId, Guid purchaseId, int amount, DateTimeOffset now, CancellationToken cancellationToken)
        => walletTransaction.RunAsync(playerId,
            token => DebitAndStoreReceiptAsync(playerId, purchaseId, amount, now, token), cancellationToken);

    private async Task<SpendCurrencyOnceResult> DebitAndStoreReceiptAsync(
        PlayerId playerId, Guid purchaseId, int amount, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var profile = await context.PlayerProfiles.SingleAsync(existing => existing.Id == playerId.Value, cancellationToken);
        var progression = PlayerProgression.Rehydrate(profile.TotalRunsStarted, profile.TotalRunsCompleted,
            profile.TotalRunsFailed, profile.TotalRunsAbandoned, profile.PalaceShardCount);
        var succeeded = progression.TrySpendCurrency(amount);
        var remaining = progression.PalaceShardCount;

        // A globally unique ID also rules out cross-account reuse. An unsuccessful attempt is a
        // final receipt too: topping up later requires a genuinely new purchase ID.
        var created = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO player_palace_shard_debits
                (purchase_id, player_id, amount, succeeded, remaining_balance, decided_at_utc)
            VALUES ({purchaseId}, {playerId.Value}, {amount}, {succeeded}, {remaining}, {now})
            ON CONFLICT (purchase_id) DO NOTHING
            """, cancellationToken);
        if (created == 0)
        {
            var receipt = await context.PalaceShardDebits.AsNoTracking().SingleOrDefaultAsync(
                existing => existing.PurchaseId == purchaseId, cancellationToken);
            if (receipt is null || receipt.PlayerId != playerId.Value || receipt.Amount != amount)
                throw new ConflictException("This purchase reference is already bound to another debit.");
            return new SpendCurrencyOnceResult(receipt.Succeeded, receipt.RemainingBalance);
        }

        if (succeeded)
        {
            profile.PalaceShardCount = remaining;
            profile.UpdatedAtUtc = now;
            await context.SaveChangesAsync(cancellationToken);
        }

        return new SpendCurrencyOnceResult(succeeded, remaining);
    }
}
