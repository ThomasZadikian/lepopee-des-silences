namespace Leds.GameEngine.Application.Runs.Spatial;

/// <summary>A real traversal and its active room; never an owner-only demonstration session.</summary>
public sealed record SpatialRunScope(Guid OwnerId, Guid RunId, Guid RoomId);

public interface ISpatialRunHallStore
{
    Task<bool> IsAvailableAsync(SpatialRunScope scope, CancellationToken cancellationToken);

    /// <summary>Returns a snapshot store tied to this scope. Reads and writes must independently
    /// check the current authoritative run and hold the necessary scope on each mutation.</summary>
    ISpatialHallPreviewStore For(SpatialRunScope scope);
}

public sealed class SpatialRunHallNavigation(ISpatialRunHallStore store, ISpatialHallPreviewLayout layout, TimeProvider time)
{
    public Task<SpatialPreviewResult> OpenAsync(SpatialRunScope scope, CancellationToken cancellationToken) =>
        UseAsync(scope, navigation => navigation.OpenBoundAsync(scope.OwnerId, scope.RoomId, cancellationToken), cancellationToken);

    public Task<SpatialPreviewResult> ReadAsync(SpatialRunScope scope, CancellationToken cancellationToken) =>
        UseAsync(scope, navigation => navigation.ReadAsync(scope.OwnerId, scope.RoomId, cancellationToken), cancellationToken);

    public Task<SpatialPreviewResult> MoveAsync(SpatialRunScope scope, SpatialPreviewOrder order, CancellationToken cancellationToken) =>
        order.RoomInstanceId != scope.RoomId
            ? Task.FromResult(new SpatialPreviewResult(SpatialPreviewStatus.BadRequest))
            : UseAsync(scope, navigation => navigation.ExecuteAsync(scope.OwnerId, order, cancellationToken), cancellationToken);

    private async Task<SpatialPreviewResult> UseAsync(SpatialRunScope scope,
        Func<SpatialHallPreviewService, Task<SpatialPreviewResult>> action, CancellationToken cancellationToken)
    {
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty
            || !await store.IsAvailableAsync(scope, cancellationToken))
            return new(SpatialPreviewStatus.NotFound);

        var navigation = new SpatialHallPreviewService(store.For(scope), layout, time);
        var result = await action(navigation);
        if (result.Status == SpatialPreviewStatus.Busy && !await store.IsAvailableAsync(scope, cancellationToken))
            return new(SpatialPreviewStatus.NotFound);

        // The illustration-exploration demo owns its fictional brooch state.
        // Staying on the same navigation DTO does not expose a run interaction.
        return result;
    }
}
