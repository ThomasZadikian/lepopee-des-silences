using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

/// <summary>Starts the authored threshold duel without selecting a graph node,
/// after the canonical spatial Palier is confirmed available.</summary>
public sealed class SpatialRunHallHimlitStart(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    ISpatialHallHimlitCombatPreparation preparation, IRunRepository runs, TimeProvider time, SpatialRunHallDeparture departure)
{
    internal static readonly NodeId HimlitSiteId = new(Guid.Parse("f9805c2a-a58a-41f2-b41f-572109856804"));

    public async Task<SpatialHallStartResult> StartAsync(SpatialRunScope scope, SpatialHallStartOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0 || order.ExpectedMovementRevision < 0
            || order.ExpectedGeometryRevision < 1)
            return new(SpatialHallStartStatus.BadRequest);
        return await transactions.ExecuteAsync(scope,
            (run, snapshot, token) => StartLocked(scope, run, snapshot, order, token), ct) ?? new(SpatialHallStartStatus.NotFound);
    }

    private async Task<SpatialHallStartResult> StartLocked(SpatialRunScope scope, Run run, SpatialPreviewSession? snapshot,
        SpatialHallStartOrder order, CancellationToken ct)
    {
        var prior = run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, HimlitSiteId);
        if (prior?.RequestId == order.RequestId)
        {
            if (prior.ExpectedRunRevision != order.ExpectedRunRevision || prior.ExpectedMovementRevision != order.ExpectedMovementRevision
                || prior.ExpectedGeometryRevision != order.ExpectedGeometryRevision)
                return new(SpatialHallStartStatus.DuplicatePayload);
            return View(SpatialHallStartStatus.Replayed, run, prior.CombatId, []);
        }

        if (run.Revision != order.ExpectedRunRevision) return new(SpatialHallStartStatus.StaleRun);
        if (prior is not null || !run.HasHallExitGuard) return new(SpatialHallStartStatus.EncounterUnavailable);
        if (run.Status != RunStatus.Active || run.HasActiveCombat || run.HasPendingRewardOffer
            || run.CurrentRoom.State != RoomState.Active || run.CurrentRoom.CurrentNodeId.HasValue)
            return new(SpatialHallStartStatus.Busy);
        if (run.GetSpatialHallGateStage() != SpatialHallGateStage.PassPresented)
            return new(SpatialHallStartStatus.ClearanceRequired);

        var profile = layout.Hall;
        if (profile.MainThreshold is not { } site) return new(SpatialHallStartStatus.EncounterUnavailable);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallStartStatus.NotArrived);
        if (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision
            || profile.GeometryRevision != order.ExpectedGeometryRevision)
            return new(SpatialHallStartStatus.StaleGeometry);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision) return new(SpatialHallStartStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == order.RequestId))
            return new(SpatialHallStartStatus.DuplicatePayload);

        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!position.HasArrived) return new(SpatialHallStartStatus.NotArrived);
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return new(SpatialHallStartStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor)) return new(SpatialHallStartStatus.Obscured);

        if (!await departure.IsPalierAvailableAsync(run, ct))
            return new(SpatialHallStartStatus.PalierUnavailable);

        var opened = await preparation.PrepareAsync(run, HimlitSiteId, ct);
        if (opened.Combat.Status != CombatStatus.Active)
            throw new InvalidOperationException("The scripted duel must first offer the party its genuine opening turns.");
        run.RecordSpatialHallEngagement(HimlitSiteId, new(order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision, opened.Combat.Id));
        await runs.UpdateAsync(run, ct);
        return View(SpatialHallStartStatus.Started, run, opened.Combat.Id, opened.OpeningEvents);
    }

    private static SpatialHallStartResult View(SpatialHallStartStatus status, Run run, CombatId id,
        IReadOnlyList<TacticalCombatEventDto> events) =>
        new(status, new(id.Value, run.Revision,
            run.ActiveTacticalCombat is { Status: CombatStatus.ScriptedDefeat } combat && combat.Id == id
                ? SpatialHallEncounterState.ScriptedDefeat : run.GetSpatialHallEncounterState(run.CurrentRoomId, HimlitSiteId),
            events));
}
