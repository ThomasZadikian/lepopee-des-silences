using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallStartOrder(
    Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision, int ExpectedGeometryRevision);

public enum SpatialHallStartStatus
{
    Started, Replayed, NotFound, BadRequest, Busy, StaleRun, StaleMovement, StaleGeometry,
    NotArrived, OutOfRange, Obscured, EncounterUnavailable, DuplicatePayload, ClearanceRequired, PalierUnavailable,
}

public sealed record SpatialHallStartView(
    Guid CombatId, long RunRevision, SpatialHallEncounterState EncounterState, IReadOnlyList<TacticalCombatEventDto> OpeningEvents);

public sealed record SpatialHallStartResult(SpatialHallStartStatus Status, SpatialHallStartView? View = null);

/// <summary>Starts the authored Watcher from the genuine spatial position, not a graph node.
/// This service is internal to the experiment until scoped turn and reward commands are wired.</summary>
public sealed class SpatialRunHallCombatStart(
    ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout, TimeProvider time,
    ICatalogContentGateway catalog, ISpatialHallWatcherCombatPreparation preparation,
    ICombatResolutionService resolution, IRunRepository runs, ISpatialRunPalierLayout? landing = null)
{
    // Stable site identity scoped by (run, room). The existing tactical NodeId slot carries it;
    // this GUID does not refer to a MapNode and is never chosen by the client.
    internal static readonly NodeId WatcherSiteId = new(Guid.Parse("7b8b5734-0868-4932-b3b2-e8768b8540ab"));

    public async Task<SpatialHallStartResult> StartWatcherAsync(
        SpatialRunScope scope, SpatialHallStartOrder order, CancellationToken cancellationToken)
    {
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty)
            return new(SpatialHallStartStatus.NotFound);
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0
            || order.ExpectedMovementRevision < 0 || order.ExpectedGeometryRevision < 1)
            return new(SpatialHallStartStatus.BadRequest);

        return await transactions.ExecuteAsync(scope with { OrdinaryBattle = true },
            (run, snapshot, ct) => StartInsideTransaction(scope, order, run, snapshot, ct), cancellationToken)
            ?? new SpatialHallStartResult(SpatialHallStartStatus.NotFound);
    }

    private async Task<SpatialHallStartResult> StartInsideTransaction(SpatialRunScope scope,
        SpatialHallStartOrder order, Run run, SpatialPreviewSession? snapshot, CancellationToken cancellationToken)
    {
        // A replay must work even after the opening or a later action ended the battle.
        var patrol = snapshot?.Patrol;
        var ambush = patrol?.Pending == true;
        var siteId = ambush ? SpatialPatrol.Site(patrol!.Used) : WatcherSiteId;
        if (patrol != null)
            for (var i = 0; i < patrol.Used; i++)
                if (run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, SpatialPatrol.Site(i))?.RequestId == order.RequestId)
                    siteId = SpatialPatrol.Site(i);
        var prior = run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, siteId);
        if (prior?.RequestId == order.RequestId)
        {
            if (prior.ExpectedRunRevision != order.ExpectedRunRevision
                || prior.ExpectedMovementRevision != order.ExpectedMovementRevision
                || prior.ExpectedGeometryRevision != order.ExpectedGeometryRevision)
                return new(SpatialHallStartStatus.DuplicatePayload);

            // Never play the opening animation or mint a new outcome for a retried request.
            return View(SpatialHallStartStatus.Replayed, run, prior.CombatId, run.Revision, [], siteId);
        }

        if (run.Revision != order.ExpectedRunRevision)
            return new(SpatialHallStartStatus.StaleRun);
        if (run.Status != RunStatus.Active || run.HasActiveCombat || run.HasPendingRewardOffer
            || run.CurrentRoom.State != RoomState.Active || run.CurrentRoom.CurrentNodeId.HasValue)
            return new(SpatialHallStartStatus.Busy);
        if (prior is not null || run.GetSpatialHallEncounterState(run.CurrentRoomId, siteId) != SpatialHallEncounterState.Available)
            return new(SpatialHallStartStatus.EncounterUnavailable);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallStartStatus.NotArrived);

        if (run.CurrentRoom.IsPalier && (!ambush || landing == null)) return new(SpatialHallStartStatus.NotFound);
        var profile = run.CurrentRoom.IsPalier ? landing!.Palier : layout.Hall;
        if (profile.Key != snapshot.LayoutKey || profile.GeometryRevision != snapshot.GeometryRevision
            || profile.GeometryRevision != order.ExpectedGeometryRevision)
            return new(SpatialHallStartStatus.StaleGeometry);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision)
            return new(SpatialHallStartStatus.StaleMovement);
        if (snapshot.Receipts.Any(receipt => receipt.Order.RequestId == order.RequestId))
            return new(SpatialHallStartStatus.DuplicatePayload);
        if (!ambush && profile.Watcher == null)
            return new(SpatialHallStartStatus.EncounterUnavailable);

        var point = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!point.HasArrived)
            return new(SpatialHallStartStatus.NotArrived);
        var site = ambush ? new SpatialPreviewSite(point.LastReachedCell, 0) : profile.Watcher!;
        var range = site.RangeInWorldUnits / profile.CellSize;
        var dx = point.LastReachedCell.Column - site.Anchor.Column;
        var dz = point.LastReachedCell.Row - site.Anchor.Row;
        if (dx * dx + dz * dz > range * range)
            return new(SpatialHallStartStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(point.LastReachedCell, site.Anchor))
            return new(SpatialHallStartStatus.Obscured);

        var resident = ambush ? null : await SpatialRunHallEncounterPreview.ReadWatcherAsync(catalog, cancellationToken);
        if (!ambush && resident is null)
            return new(SpatialHallStartStatus.EncounterUnavailable);

        var opened = await preparation.PrepareAsync(run, siteId, resident, cancellationToken);
        var fight = opened.Combat;
        run.RecordSpatialHallEngagement(siteId, new(order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision, fight.Id));
        if (fight.Status is not (CombatStatus.Active or CombatStatus.Completed or CombatStatus.Failed))
            throw new InvalidOperationException("The Watcher opened into an unsupported battle state.");

        var resultingRevision = checked(run.Revision + 1);
        var reward = fight.Status is CombatStatus.Completed or CombatStatus.Failed
            ? await resolution.ApplyOutcomeAsync(run, fight, time.GetUtcNow(), cancellationToken) : null;
        if (reward is null)
            await runs.UpdateAsync(run, cancellationToken);
        else
            await runs.UpdateWithRewardAsync(run, reward, cancellationToken);

        return View(SpatialHallStartStatus.Started, run, fight.Id, resultingRevision, opened.OpeningEvents, siteId);
    }

    private static SpatialHallStartResult View(SpatialHallStartStatus status, Run run, CombatId combatId,
        long revision, IReadOnlyList<TacticalCombatEventDto> events, NodeId siteId) =>
        new(status, new(combatId.Value, revision, run.GetSpatialHallEncounterState(run.CurrentRoomId, siteId), events));
}
