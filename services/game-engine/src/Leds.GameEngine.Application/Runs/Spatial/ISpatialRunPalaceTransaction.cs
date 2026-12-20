using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Spatial;

/// <summary>Locks the owned current spatial Hall or Palier for Écho narrative writes only.
/// No room departure, pending reward offer or combat scope is granted.</summary>
public interface ISpatialRunPalaceTransaction
{
    Task<T?> ExecuteNarrativeAsync<T>(SpatialRunScope scope,
        Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken) where T : class;
}
