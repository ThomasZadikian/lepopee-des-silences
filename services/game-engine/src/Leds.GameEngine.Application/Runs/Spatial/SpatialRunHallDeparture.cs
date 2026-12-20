using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallDepartureOrder(Guid RequestId, Guid DuelId, long ExpectedRunRevision);

public enum SpatialHallDepartureStatus
{
    Applied, Replayed, NotFound, BadRequest, DuplicatePayload, StaleRun, DuelNotReady, PalierUnavailable,
}

public sealed record SpatialHallDepartureView(Guid SourceRoomId, Guid DestinationRoomId, Guid DuelId, long AppliedRunRevision);
public sealed record SpatialHallDepartureResult(SpatialHallDepartureStatus Status, SpatialHallDepartureView? View = null);
public sealed record SpatialHallDepartureCommit(SpatialHallDepartureResult Result, SpatialPreviewSession? Arrival = null);

public interface ISpatialRunPalierArrivalPreparation
{
    const string LayoutKey = "palier.spatial.1";

    /// <summary>Pure construction of the published Palier entry. Null means the room is not playable.</summary>
    SpatialPreviewSession? Prepare(SpatialRunScope arrival);
}

/// <summary>Locks/authenticates the source Hall and atomically saves the run and its new spatial snapshot.
/// Allows read-only receipt replay from the same historical Hall; never allows a second departure.</summary>
public interface ISpatialRunHallDepartureTransaction
{
    Task<SpatialHallDepartureResult?> ExecuteAsync(SpatialRunScope scope,
        Func<Run, CancellationToken, Task<SpatialHallDepartureCommit>> prepare, CancellationToken ct);
}

/// <summary>Internal outro acknowledgement. A Palier without a playable profile cannot receive the run.</summary>
public sealed class SpatialRunHallDeparture(ISpatialRunHallDepartureTransaction transaction,
    ICatalogContentGateway catalog, IRunGenerator rooms, ISpatialRunPalierArrivalPreparation arrivalPreparation,
    IAmbientPalaceLawPromulgator laws, IOutboxWriter outbox)
{
    public Task<SpatialHallDepartureResult> AcknowledgeAsync(SpatialRunScope scope, SpatialHallDepartureOrder order,
        CancellationToken ct) => order.RequestId == Guid.Empty || order.DuelId == Guid.Empty
            || order.ExpectedRunRevision < 0 || order.ExpectedRunRevision == long.MaxValue
                ? Task.FromResult(new SpatialHallDepartureResult(SpatialHallDepartureStatus.BadRequest))
                : ExecuteAsync(scope, order, ct);

    private async Task<SpatialHallDepartureResult> ExecuteAsync(SpatialRunScope scope, SpatialHallDepartureOrder order,
        CancellationToken ct) => await transaction.ExecuteAsync(scope,
            (run, token) => PrepareLockedAsync(scope, order, run, token), ct) ?? new(SpatialHallDepartureStatus.NotFound);

    private async Task<SpatialHallDepartureCommit> PrepareLockedAsync(SpatialRunScope scope,
        SpatialHallDepartureOrder order, Run run, CancellationToken ct)
    {
        var source = new RoomId(scope.RoomId);
        if (run.GetSpatialHallDepartureReceipt(source) is { } previous)
        {
            if (previous.RequestId != order.RequestId)
                return NoChange(SpatialHallDepartureStatus.NotFound);
            return previous.DuelId.Value == order.DuelId && previous.ExpectedRunRevision == order.ExpectedRunRevision
                ? new(View(SpatialHallDepartureStatus.Replayed, source, previous))
                : NoChange(SpatialHallDepartureStatus.DuplicatePayload);
        }
        if (run.CurrentRoomId != source) return NoChange(SpatialHallDepartureStatus.NotFound);
        var site = SpatialRunHallHimlitStart.HimlitSiteId;
        if (run.GetSpatialHallEngagementReceipt(source, site)?.RequestId == order.RequestId
            || run.GetSpatialHallTurnFingerprint(site, order.RequestId) is not null
            || Enum.GetValues<SpatialHallGateAction>().Any(action => run.GetSpatialHallGateReceipt(action)?.RequestId == order.RequestId))
            return NoChange(SpatialHallDepartureStatus.DuplicatePayload);
        if (run.Revision != order.ExpectedRunRevision) return NoChange(SpatialHallDepartureStatus.StaleRun);
        var duelId = new CombatId(order.DuelId);
        if (!run.CanAcknowledgeSpatialHallDuel(site, duelId)) return NoChange(SpatialHallDepartureStatus.DuelNotReady);

        var destination = await ResolveDestinationAsync(run, ct);
        if (destination is null) return NoChange(SpatialHallDepartureStatus.PalierUnavailable);
        var next = await rooms.GenerateSpecificRoomAsync(run, destination, ct);
        if (!next.IsPalier || next.Depth != run.CurrentDepth + 1 || next.Id == run.CurrentRoomId
            || next.State != RoomState.Active || next.CurrentNodeId.HasValue)
            return NoChange(SpatialHallDepartureStatus.PalierUnavailable);
        var arrival = PrepareArrival(scope with { RoomId = next.Id.Value });
        if (arrival is null) return NoChange(SpatialHallDepartureStatus.PalierUnavailable);

        var left = run.CurrentRoom;
        var previousLaws = AmbientPalaceLawPromulgator.CaptureDepartureKeys(run);
        var receipt = run.ConfirmSpatialHallDeparture(site, duelId, order.RequestId, order.ExpectedRunRevision, next);
        run.AssignAmbientWeatherForCurrentRoom();
        await laws.PromulgateForRoomTransitionAsync(run, next, previousLaws, ct);
        await ServantRelationship.StagePassageAsync(outbox, run, left, next, ct);
        run.CaptureRoomEntryState();
        return new(View(SpatialHallDepartureStatus.Applied, source, receipt), arrival);
    }

    // Preflight under the authorized source lock before entering a duel that cannot be left.
    // The later acknowledgement still revalidates the live descriptor and generates the real room.
    internal async Task<bool> IsPalierAvailableAsync(Run run, CancellationToken ct) =>
        await ResolveDestinationAsync(run, ct) is not null
        && PrepareArrival(new(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value)) is not null;

    private async Task<CatalogRoomDefinition?> ResolveDestinationAsync(Run run, CancellationToken ct)
    {
        var definitions = await catalog.ListRoomDefinitionsAsync(ct);
        var hall = definitions.SingleOrDefault(room => room.Key == Room.HallCatalogKey);
        return hall is null ? null : HallPassage.FindPalier(hall, definitions, run.CurrentDepth + 1);
    }

    private SpatialPreviewSession? PrepareArrival(SpatialRunScope scope)
    {
        var arrival = arrivalPreparation.Prepare(scope);
        if (arrival is null || arrival.OwnerId != scope.OwnerId || arrival.RoomInstanceId != scope.RoomId
            || arrival.LayoutKey != ISpatialRunPalierArrivalPreparation.LayoutKey || arrival.GeometryRevision < 1
            || arrival.StorageRevision != 0 || arrival.MovementRevision != 0 || arrival.Walk is not null
            || arrival.InteractionRevision != 0 || arrival.Receipts is not { Length: 0 }
            || arrival.InteractionReceipts is { Length: > 0 } || arrival.BroochStage != SpatialBroochStages.Unoffered)
            return null;
        return arrival;
    }

    private static SpatialHallDepartureCommit NoChange(SpatialHallDepartureStatus status) => new(new(status));

    private static SpatialHallDepartureResult View(SpatialHallDepartureStatus status, RoomId source,
        SpatialHallDepartureReceipt receipt) => new(status, new(source.Value, receipt.DestinationRoomId.Value,
            receipt.DuelId.Value, receipt.AppliedRunRevision));
}
