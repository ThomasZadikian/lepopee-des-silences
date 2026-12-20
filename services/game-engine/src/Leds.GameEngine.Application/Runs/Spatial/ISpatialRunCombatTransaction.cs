using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Spatial;

/// <summary>Exclusively authorizes and locks a real spatial run/current Hall against movement and
/// other writers. The callback's repository and outbox writes share this transaction; it must
/// not send external mutations. No callback is invoked for an inaccessible scope.</summary>
public interface ISpatialRunCombatTransaction
{
    Task<T?> ExecuteAsync<T>(SpatialRunScope scope,
        Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken) where T : class;
}
