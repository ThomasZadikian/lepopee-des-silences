using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Palace;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialPalaceChoiceOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision, string OfferId, string ChoiceId);

public enum SpatialPalaceChoiceStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, NotOffered, StaleRun, StaleMovement, StaleGeometry, NotArrived, DuplicatePayload,
}

public sealed record SpatialPalaceChoiceResult(SpatialPalaceChoiceStatus Status, long? RunRevision = null, PalaceView? Ambience = null);

/// <summary>Écho choices preserve their original panel-based semantics; they are not NPC interactions.
/// Unlike inspections at a known landmark, they require a confirmed stationary party but no NPC proximity.</summary>
public sealed class SpatialRunPalaceChoices(ISpatialRunPalaceTransaction transaction, ISpatialPalaceLayout layouts,
    IRunRepository runs, IOutboxWriter outbox, TimeProvider time)
{
    public async Task<SpatialPalaceChoiceResult> ChooseAsync(SpatialRunScope scope, SpatialPalaceChoiceOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision is < 0 or long.MaxValue || order.ExpectedMovementRevision < 0
            || order.ExpectedGeometryRevision < 1 || !Run.IsSpatialPalaceChoiceKey(order.OfferId) || !Run.IsSpatialPalaceChoiceKey(order.ChoiceId))
            return new(SpatialPalaceChoiceStatus.BadRequest);

        return await transaction.ExecuteNarrativeAsync(scope, (run, snapshot, token) =>
            ChooseLockedAsync(scope, run, snapshot, order, token), ct) ?? new(SpatialPalaceChoiceStatus.NotFound);
    }

    private async Task<SpatialPalaceChoiceResult> ChooseLockedAsync(SpatialRunScope scope, Run run,
        SpatialPreviewSession? snapshot, SpatialPalaceChoiceOrder order, CancellationToken ct)
    {
        var ambience = PalaceLife.Project(run);
        if (ambience is null) return new(SpatialPalaceChoiceStatus.NotFound);
        var receipt = new SpatialPalaceChoiceReceipt(scope.RoomId, order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision, order.OfferId, order.ChoiceId);
        if (run.HasSpatialPalaceChoiceRequest(receipt.RequestId))
            return run.IsExactSpatialPalaceChoice(receipt) ? new(SpatialPalaceChoiceStatus.Replayed, run.Revision, ambience)
                : new(SpatialPalaceChoiceStatus.DuplicatePayload);
        if (!run.CanUseSpatialPalace) return new(SpatialPalaceChoiceStatus.Busy);
        if (run.Revision != receipt.ExpectedRunRevision) return new(SpatialPalaceChoiceStatus.StaleRun, run.Revision, ambience);

        var geometry = (run.CurrentRoom.IsEntranceHall ? layouts.Hall : layouts.Palier).Navigation;
        if (order.ExpectedGeometryRevision != geometry.GeometryRevision
            || snapshot is not null && (snapshot.LayoutKey != geometry.Key || snapshot.GeometryRevision != geometry.GeometryRevision))
            return new(SpatialPalaceChoiceStatus.StaleGeometry);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialPalaceChoiceStatus.NotArrived);
        if (snapshot.MovementRevision != receipt.ExpectedMovementRevision)
            return new(SpatialPalaceChoiceStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == receipt.RequestId)
            || run.ReadSpatialPalaceDiscoveries().Any(entry => entry.RequestId == receipt.RequestId))
            return new(SpatialPalaceChoiceStatus.DuplicatePayload);
        if (!SpatialHallPreviewService.ReadPosition(snapshot, geometry, time.GetUtcNow()).HasArrived)
            return new(SpatialPalaceChoiceStatus.NotArrived);
        if (!PalaceChoicePolicy.IsOffered(ambience, order.OfferId, order.ChoiceId))
            return new(SpatialPalaceChoiceStatus.NotOffered, run.Revision, ambience);

        run.RecordSpatialPalaceChoice(receipt);
        var resolved = await PalaceChoicePolicy.StageConfirmedAsync(run, order.OfferId, order.ChoiceId, outbox, ct);
        await runs.UpdateAsync(run, ct);
        return new(SpatialPalaceChoiceStatus.Applied, run.Revision, resolved);
    }
}
