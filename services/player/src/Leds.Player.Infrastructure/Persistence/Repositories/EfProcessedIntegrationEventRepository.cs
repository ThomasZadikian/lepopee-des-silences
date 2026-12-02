using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Internal.ConsumeRunOutcome;
using Leds.Player.Domain.Players;
using Microsoft.EntityFrameworkCore;

namespace Leds.Player.Infrastructure.Persistence.Repositories;

public sealed class EfProcessedIntegrationEventRepository(PlayerDbContext context) : IProcessedIntegrationEventRepository
{
    public async Task<ConsumeRunOutcomeResponse> ExecuteOnceAsync(
        Guid eventId,
        string type,
        DateTime processedAtUtc,
        Func<CancellationToken, Task<ConsumeRunOutcomeResponse>> apply,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.ReadCommitted, cancellationToken);

        // A replay waits for the current transaction. If that transaction rolls back,
        // PostgreSQL lets the replay claim the event instead of losing it.
        var claimed = await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO player_processed_integration_events (event_id, type, processed_at_utc)
            VALUES ({eventId}, {type}, {processedAtUtc})
            ON CONFLICT (event_id) DO NOTHING
            """, cancellationToken);

        if (claimed == 0)
        {
            return new ConsumeRunOutcomeResponse(true, "Event already processed (idempotent).");
        }

        // IPlayerProfileRepository also uses this scoped DbContext. Its SaveChanges
        // does not commit this outer transaction.
        var result = await apply(cancellationToken);
        if (result.Processed)
        {
            await transaction.CommitAsync(cancellationToken);
        }

        return result; // Disposal rolls back if the outcome was rejected or an exception escaped.
    }

    public async Task<bool> LockPlayerAsync(PlayerId playerId, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Run outcome locking requires an active transaction.");
        }

        var rows = await context.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM player_profiles WHERE id = {playerId.Value} FOR UPDATE
            """).ToListAsync(cancellationToken);
        return rows.Count != 0;
    }
}
