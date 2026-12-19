using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallRestOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision);
public sealed record SpatialHallRestView(string SiteId, SpatialCell ApproachCell, double Range, bool Used,
    int RecoveryPercent, long RunRevision);
public enum SpatialHallRestStatus
{
    Rested, Replayed, NotFound, BadRequest, Used, Busy, StaleRun, StaleMovement, StaleGeometry, NotArrived, OutOfRange,
    Obscured, DuplicatePayload,
}
public sealed record SpatialHallRestResult(SpatialHallRestStatus Status, SpatialHallRestView? Site = null, RunDto? Run = null);

public sealed class SpatialRunHallRest(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, TimeProvider time)
{
    public async Task<SpatialHallRestView?> ReadAsync(SpatialRunScope scope, CancellationToken ct)
    {
        if (layout.Hall.Campfire is not { } site) return null;
        var result = await transactions.ExecuteAsync(scope, (run, _, _) =>
            Task.FromResult(new RestReading(run.Status == RunStatus.Active && run.CurrentRoom.State == RoomState.Active
                ? View(run, site) : null)), ct);
        return result?.Site;
    }

    private sealed record RestReading(SpatialHallRestView? Site);

    public async Task<SpatialHallRestResult> UseAsync(SpatialRunScope scope, SpatialHallRestOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0 || order.ExpectedMovementRevision < 0
            || order.ExpectedGeometryRevision < 1)
            return new(SpatialHallRestStatus.BadRequest);

        return await transactions.ExecuteAsync(scope,
            (run, projection, token) => UseLocked(scope, run, projection, order, token), ct) ?? new(SpatialHallRestStatus.NotFound);
    }

    private async Task<SpatialHallRestResult> UseLocked(SpatialRunScope scope, Run run, SpatialPreviewSession? snapshot,
        SpatialHallRestOrder order, CancellationToken ct)
    {
        var profile = layout.Hall;
        if (profile.Campfire is not { } site) return new(SpatialHallRestStatus.NotFound);
        var receipt = new SpatialHallRestReceipt(order.RequestId, order.ExpectedRunRevision, order.ExpectedMovementRevision,
            order.ExpectedGeometryRevision);
        if (run.GetSpatialHallRestReceipt() is { } previous && previous.RequestId == order.RequestId)
            return previous == receipt ? new(SpatialHallRestStatus.Replayed, View(run, site), RunDto.FromDomain(run))
                : new(SpatialHallRestStatus.DuplicatePayload);
        if (run.CurrentRoom.HallExitRestUsed) return new(SpatialHallRestStatus.Used, View(run, site));
        if (!run.CanUseSpatialHallRest) return new(SpatialHallRestStatus.Busy);
        if (run.Revision != order.ExpectedRunRevision) return new(SpatialHallRestStatus.StaleRun, View(run, site));
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallRestStatus.NotArrived);
        if (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision
            || order.ExpectedGeometryRevision != profile.GeometryRevision)
            return new(SpatialHallRestStatus.StaleGeometry);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision) return new(SpatialHallRestStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == order.RequestId))
            return new(SpatialHallRestStatus.DuplicatePayload);

        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!position.HasArrived) return new(SpatialHallRestStatus.NotArrived);
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return new(SpatialHallRestStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor)) return new(SpatialHallRestStatus.Obscured);

        run.UseSpatialHallRest(receipt);
        await runs.UpdateAsync(run, ct);
        return new(SpatialHallRestStatus.Rested, View(run, site), RunDto.FromDomain(run));
    }

    private static SpatialHallRestView View(Run run, SpatialPreviewSite site) => new(
        "feu-du-hall", site.Anchor, site.RangeInWorldUnits, run.CurrentRoom.HallExitRestUsed,
        Run.RestRecoveryPercent, run.Revision);
}
