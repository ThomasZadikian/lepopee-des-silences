using System.Data;
using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Common.Exceptions;
using Leds.Player.Domain.Players;
using Microsoft.EntityFrameworkCore;

namespace Leds.Player.Infrastructure.Persistence.Repositories;

public sealed class EfPlayerWalletTransaction(PlayerDbContext context) : IPlayerWalletTransaction
{
    public async Task<TResult> RunAsync<TResult>(PlayerId playerId, Func<CancellationToken, Task<TResult>> mutate,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        // Competes with the projection consumers' FOR UPDATE lock on the same row.
        // NO KEY UPDATE also permits the purchase receipt FK check within this transaction.
        var locked = await context.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM player_profiles WHERE id = {playerId.Value} FOR NO KEY UPDATE
            """).ToListAsync(cancellationToken);
        if (locked.Count == 0)
            throw new NotFoundException("Player", playerId.Value);

        var result = await mutate(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
