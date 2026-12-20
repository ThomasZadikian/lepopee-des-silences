using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Palace;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialPalaceSite(SpatialPalaceLandmark Landmark, SpatialCell Cell, double Range);

public sealed record SpatialPalaceRoomLayout(SpatialPreviewLayout Navigation, IReadOnlyList<SpatialPalaceSite> Sites);

public interface ISpatialPalaceLayout
{
    SpatialPalaceRoomLayout Hall { get; }
    SpatialPalaceRoomLayout Palier { get; }
}

public sealed record SpatialPalaceDiscoveryOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision, SpatialPalaceLandmark Landmark);

public sealed record SpatialPalaceDiscoverySite(SpatialPalaceLandmark Landmark, SpatialCell Cell, double Range, bool Discovered);

public sealed record SpatialPalaceDiscoveryView(long RunRevision, IReadOnlyList<SpatialPalaceDiscoverySite> Sites, PalaceView Ambience);

public enum SpatialPalaceDiscoveryStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, Discovered, StaleRun, StaleMovement, StaleGeometry, NotArrived,
    OutOfRange, Obscured, DuplicatePayload,
}

public sealed record SpatialPalaceDiscoveryResult(SpatialPalaceDiscoveryStatus Status, SpatialPalaceDiscoveryView? View = null);

/// <summary>Two distinct arrived inspections per room, not node depth, movement clicks, or kills.</summary>
public sealed class SpatialRunPalaceDiscovery(ISpatialRunPalaceTransaction transaction, ISpatialPalaceLayout layouts,
    IRunRepository runs, TimeProvider time)
{
    private sealed record ReadResult(SpatialPalaceDiscoveryView? View);

    public async Task<SpatialPalaceDiscoveryView?> ReadAsync(SpatialRunScope scope, CancellationToken ct) =>
        (await transaction.ExecuteNarrativeAsync(scope, (run, _, _) =>
            Task.FromResult(new ReadResult(run.Status == RunStatus.Active ? View(run, Layout(run)) : null)), ct))?.View;

    public async Task<SpatialPalaceDiscoveryResult> InspectAsync(SpatialRunScope scope, SpatialPalaceDiscoveryOrder order,
        CancellationToken ct)
    {
        if (!Enum.IsDefined(order.Landmark) || order.RequestId == Guid.Empty || order.ExpectedRunRevision is < 0 or long.MaxValue
            || order.ExpectedMovementRevision < 0 || order.ExpectedGeometryRevision < 1)
            return new(SpatialPalaceDiscoveryStatus.BadRequest);

        return await transaction.ExecuteNarrativeAsync(scope, (run, snapshot, token) =>
            InspectLockedAsync(scope, run, snapshot, order, token), ct) ?? new(SpatialPalaceDiscoveryStatus.NotFound);
    }

    private async Task<SpatialPalaceDiscoveryResult> InspectLockedAsync(SpatialRunScope scope, Run run,
        SpatialPreviewSession? snapshot, SpatialPalaceDiscoveryOrder order, CancellationToken ct)
    {
        var room = Layout(run);
        if (PalaceLife.Project(run) is null || room.Sites.SingleOrDefault(site => site.Landmark == order.Landmark) is not { } site)
            return new(SpatialPalaceDiscoveryStatus.NotFound);
        var receipt = new SpatialPalaceDiscoveryReceipt(order.Landmark, order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision);
        var previous = run.ReadSpatialPalaceDiscoveries();
        if (previous.SingleOrDefault(past => past.RequestId == order.RequestId) is { } recorded)
            return recorded == receipt ? Result(SpatialPalaceDiscoveryStatus.Replayed) : new(SpatialPalaceDiscoveryStatus.DuplicatePayload);
        if (previous.Any(past => past.Landmark == order.Landmark)) return Result(SpatialPalaceDiscoveryStatus.Discovered);
        if (!run.CanUseSpatialPalace) return new(SpatialPalaceDiscoveryStatus.Busy);
        if (run.Revision != receipt.ExpectedRunRevision) return Result(SpatialPalaceDiscoveryStatus.StaleRun);
        var geometry = room.Navigation;
        if (order.ExpectedGeometryRevision != geometry.GeometryRevision
            || snapshot is not null && (snapshot.LayoutKey != geometry.Key || snapshot.GeometryRevision != geometry.GeometryRevision))
            return new(SpatialPalaceDiscoveryStatus.StaleGeometry);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialPalaceDiscoveryStatus.NotArrived);
        if (snapshot.MovementRevision != receipt.ExpectedMovementRevision) return new(SpatialPalaceDiscoveryStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == receipt.RequestId)
            || run.HasSpatialPalaceChoiceRequest(receipt.RequestId))
            return new(SpatialPalaceDiscoveryStatus.DuplicatePayload);

        var position = SpatialHallPreviewService.ReadPosition(snapshot, geometry, time.GetUtcNow());
        if (!position.HasArrived) return new(SpatialPalaceDiscoveryStatus.NotArrived);
        // Once the walk has completed, a conversation may have been heard en route.
        // Never accept a planned path before arrival or coordinates from the client.
        var range = site.Range / geometry.CellSize;
        var nearby = (snapshot.Walk?.Path ?? [position.LastReachedCell]).Where(cell =>
            Math.Pow(cell.Column - site.Cell.Column, 2) + Math.Pow(cell.Row - site.Cell.Row, 2) <= range * range).ToArray();
        if (nearby.Length == 0) return new(SpatialPalaceDiscoveryStatus.OutOfRange);
        if (!nearby.Any(cell => geometry.Grid.HasLineOfSight(cell, site.Cell)))
            return new(SpatialPalaceDiscoveryStatus.Obscured);

        run.RecordSpatialPalaceDiscovery(receipt);
        await runs.UpdateAsync(run, ct);
        return Result(SpatialPalaceDiscoveryStatus.Applied);

        SpatialPalaceDiscoveryResult Result(SpatialPalaceDiscoveryStatus status) => new(status, View(run, room));
    }

    private SpatialPalaceRoomLayout Layout(Run run) => run.CurrentRoom.IsEntranceHall ? layouts.Hall : layouts.Palier;

    private static SpatialPalaceDiscoveryView? View(Run run, SpatialPalaceRoomLayout room)
    {
        if (PalaceLife.Project(run) is not { } ambience) return null;
        var found = run.ReadSpatialPalaceDiscoveries();
        return new(run.Revision, room.Sites.Select(site => new SpatialPalaceDiscoverySite(
            site.Landmark, site.Cell, site.Range, found.Any(receipt => receipt.Landmark == site.Landmark))).ToArray(), ambience);
    }
}
