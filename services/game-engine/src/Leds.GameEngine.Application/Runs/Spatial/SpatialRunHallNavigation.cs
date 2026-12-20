using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Application.Runs.Spatial;

/// <summary>A real traversal and its active room; never an owner-only demonstration session.</summary>
public sealed record SpatialRunScope(Guid OwnerId, Guid RunId, Guid RoomId)
{
    public bool OrdinaryBattle { get; init; }
}

public interface ISpatialRunHallStore
{
    Task<bool> IsAvailableAsync(SpatialRunScope scope, CancellationToken cancellationToken,
        string catalogRoomKey = Room.HallCatalogKey);

    Task<string?> FindAvailableRoomKeyAsync(SpatialRunScope scope, CancellationToken cancellationToken);

    /// <summary>Returns a snapshot store tied to this scope. Reads and writes must independently
    /// check the current authoritative run and hold the necessary scope on each mutation.</summary>
    ISpatialHallPreviewStore For(SpatialRunScope scope, string catalogRoomKey = Room.HallCatalogKey);
}

public interface ISpatialRunPalierLayout
{
    SpatialPreviewLayout Palier { get; }
}

public sealed class SpatialRunHallNavigation(
    ISpatialRunHallStore store, ISpatialHallPreviewLayout hall, ISpatialRunPalierLayout palier, TimeProvider time,
    ISpatialRunCombatTransaction transactions)
{
    public Task<SpatialPreviewResult> OpenAsync(SpatialRunScope scope, CancellationToken cancellationToken) =>
        UseAsync(scope, navigation => navigation.OpenBoundAsync(scope.OwnerId, scope.RoomId, cancellationToken), false, cancellationToken);

    public Task<SpatialPreviewResult> ReadAsync(SpatialRunScope scope, CancellationToken cancellationToken) =>
        UseAsync(scope, navigation => navigation.ReadAsync(scope.OwnerId, scope.RoomId, cancellationToken), false, cancellationToken);

    public Task<SpatialPreviewResult> MoveAsync(SpatialRunScope scope, SpatialPreviewOrder order, CancellationToken cancellationToken) =>
        order.RoomInstanceId != scope.RoomId
            ? Task.FromResult(new SpatialPreviewResult(SpatialPreviewStatus.BadRequest))
            : UseAsync(scope, navigation => navigation.ExecuteAsync(scope.OwnerId, order, cancellationToken), true, cancellationToken);

    private async Task<SpatialPreviewResult> UseAsync(SpatialRunScope scope,
        Func<SpatialHallPreviewService, Task<SpatialPreviewResult>> action, bool movement, CancellationToken cancellationToken)
    {
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty)
            return new(SpatialPreviewStatus.NotFound);

        var key = await store.FindAvailableRoomKeyAsync(scope, cancellationToken);
        var selectedLayout = key switch
        {
            Room.HallCatalogKey => hall,
            Room.PalierCatalogKey => new BoundRoomLayout(palier.Palier),
            _ => null,
        };
        if (key is null || selectedLayout is null)
            return await PendingMerchantNavigationAsync(scope, movement, cancellationToken);

        var navigation = new SpatialHallPreviewService(store.For(scope, key), selectedLayout, time);
        var result = await action(navigation);
        if (result.Status is SpatialPreviewStatus.Busy or SpatialPreviewStatus.NotFound
            && !await store.IsAvailableAsync(scope, cancellationToken, key))
            return await PendingMerchantNavigationAsync(scope, movement, cancellationToken);

        // The illustration-exploration demo owns its fictional brooch state.
        // Staying on the same navigation DTO does not expose a run interaction.
        return result;
    }
    private async Task<SpatialPreviewResult> PendingMerchantNavigationAsync(
        SpatialRunScope scope, bool movement, CancellationToken ct)
    {
        // Only a valid committed merchant reservation opens this trusted read fallback.
        // Ordinary rewards/combat still block the room, and no movement/create write can run.
        var reading = await transactions.ExecuteAsync(scope, (run, snapshot, _) =>
        {
            var result = run.GetSpatialMerchantIntent() is null || snapshot is null
                ? new SpatialPreviewResult(SpatialPreviewStatus.NotFound)
                : movement ? new SpatialPreviewResult(SpatialPreviewStatus.Busy)
                : SpatialHallPreviewService.ReadSnapshot(snapshot, hall.Hall, time.GetUtcNow());
            return Task.FromResult(new PendingMerchantNavigationReading(result));
        }, ct);
        return reading?.Result ?? new(SpatialPreviewStatus.NotFound);
    }

    private sealed record PendingMerchantNavigationReading(SpatialPreviewResult Result);

    private sealed record BoundRoomLayout(SpatialPreviewLayout Hall) : ISpatialHallPreviewLayout;
}
