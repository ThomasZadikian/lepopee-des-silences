using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallGateOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision, SpatialHallGateAction Action);
public sealed record SpatialHallGateSite(string SiteId, SpatialCell ApproachCell, double Range);
public sealed record SpatialHallGateView(SpatialHallGateStage Stage, SpatialHallGateSite Registry, SpatialHallGateSite Post,
    long RunRevision)
{
    public string? Evidence { get; init; }
    public bool HasClearance => Stage == SpatialHallGateStage.PassPresented;
}
public enum SpatialHallGateStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, AlreadyApplied, StaleRun, StaleMovement, StaleGeometry,
    NotArrived, OutOfRange, Obscured, PassMissing, DuplicatePayload,
}
public sealed record SpatialHallGateResult(SpatialHallGateStatus Status, SpatialHallGateView? View = null);

/// <summary>Room-local register and guard-post authorization. The stair and the
/// scripted duel are deliberately out of scope until the destination can be resumed.</summary>
public sealed class SpatialRunHallGate(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, TimeProvider time)
{
    private sealed record GateReading(SpatialHallGateView? View);

    public async Task<SpatialHallGateView?> ReadAsync(SpatialRunScope scope, CancellationToken ct)
    {
        if (layout.Hall.Register is not { } register || layout.Hall.GatePost is not { } post) return null;
        var reading = await transactions.ExecuteAsync(scope, (run, _, _) =>
            Task.FromResult(new GateReading(run.Status == RunStatus.Active && run.CurrentRoom.State == RoomState.Active
                ? View(run, register, post) : null)), ct);
        return reading?.View;
    }

    public async Task<SpatialHallGateResult> ActAsync(SpatialRunScope scope, SpatialHallGateOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0 || order.ExpectedMovementRevision < 0
            || order.ExpectedGeometryRevision < 1 || !Enum.IsDefined(order.Action))
            return new(SpatialHallGateStatus.BadRequest);

        return await transactions.ExecuteAsync(scope,
            (run, projection, token) => ActLocked(scope, run, projection, order, token), ct) ?? new(SpatialHallGateStatus.NotFound);
    }

    private async Task<SpatialHallGateResult> ActLocked(SpatialRunScope scope, Run run, SpatialPreviewSession? snapshot,
        SpatialHallGateOrder order, CancellationToken ct)
    {
        var profile = layout.Hall;
        if (profile.Register is not { } register || profile.GatePost is not { } post)
            return new(SpatialHallGateStatus.NotFound);
        var receipt = new SpatialHallGateReceipt(order.RequestId, order.ExpectedRunRevision, order.ExpectedMovementRevision,
            order.ExpectedGeometryRevision, order.Action);
        foreach (var action in Enum.GetValues<SpatialHallGateAction>())
            if (run.GetSpatialHallGateReceipt(action) is { } previous && previous.RequestId == order.RequestId)
                return previous == receipt ? new(SpatialHallGateStatus.Replayed, View(run, register, post))
                    : new(SpatialHallGateStatus.DuplicatePayload);

        if (!run.CanActOnSpatialHallGate) return new(SpatialHallGateStatus.Busy);
        if (run.Revision != order.ExpectedRunRevision) return new(SpatialHallGateStatus.StaleRun, View(run, register, post));
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallGateStatus.NotArrived);
        if (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision
            || order.ExpectedGeometryRevision != profile.GeometryRevision)
            return new(SpatialHallGateStatus.StaleGeometry);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision) return new(SpatialHallGateStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == order.RequestId))
            return new(SpatialHallGateStatus.DuplicatePayload);

        var site = order.Action == SpatialHallGateAction.Sign ? register : post;
        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!position.HasArrived) return new(SpatialHallGateStatus.NotArrived);
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return new(SpatialHallGateStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor)) return new(SpatialHallGateStatus.Obscured);

        var stage = run.GetSpatialHallGateStage();
        if (stage == SpatialHallGateStage.Uncommitted && order.Action == SpatialHallGateAction.Present && run.HallPassEvidence() == null)
            return new(SpatialHallGateStatus.PassMissing, View(run, register, post));
        if ((order.Action == SpatialHallGateAction.Sign && stage != SpatialHallGateStage.Uncommitted)
            || (order.Action == SpatialHallGateAction.Present && stage == SpatialHallGateStage.PassPresented))
            return new(SpatialHallGateStatus.AlreadyApplied, View(run, register, post));

        run.RecordSpatialHallGateDecision(receipt);
        await runs.UpdateAsync(run, ct);
        return new(SpatialHallGateStatus.Applied, View(run, register, post));
    }

    private static SpatialHallGateView View(Run run, SpatialPreviewSite register, SpatialPreviewSite post) => new(
        run.GetSpatialHallGateStage(), new("registre-du-hall", register.Anchor, register.RangeInWorldUnits),
        new("poste-du-seuil", post.Anchor, post.RangeInWorldUnits), run.Revision) { Evidence = run.HallPassEvidence() };
}
