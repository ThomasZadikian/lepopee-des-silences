using Leds.Player.Application.Internal.ConsumeRunOutcome;
using Leds.Player.Domain.Players;

namespace Leds.Player.Application.Abstractions;

public interface IProcessedIntegrationEventRepository
{
    // Runs apply in the same transaction as the event marker, unless the event was already processed.
    Task<ConsumeRunOutcomeResponse> ExecuteOnceAsync(
        Guid eventId,
        string type,
        DateTime processedAtUtc,
        Func<CancellationToken, Task<ConsumeRunOutcomeResponse>> apply,
        CancellationToken cancellationToken);

    // Within ExecuteOnceAsync, serializes distinct outcomes changing the same player profile.
    Task<bool> LockPlayerAsync(PlayerId playerId, CancellationToken cancellationToken);
}
