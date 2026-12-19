using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallCrackedTrayOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision, string? ChoiceId);

public enum SpatialHallCrackedTrayState { Available, Busy, Resolved }

public sealed record SpatialHallCrackedTrayEncounter(string ResolutionKind, string Title, string Description,
    bool RequiresPlayerChoice, IReadOnlyCollection<NodeEventChoiceDto> Choices, IReadOnlyCollection<NarrativeFragmentDto> NarrativeFragments);

public sealed record SpatialHallCrackedTrayView(string SiteId, SpatialCell ApproachCell, double Range, long RunRevision,
    SpatialHallCrackedTrayState State, SpatialHallCrackedTrayEncounter Encounter, ChosenEventOptionResultDto? Result);

public enum SpatialHallCrackedTrayStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, Resolved, StaleRun, StaleMovement, StaleGeometry,
    NotArrived, OutOfRange, Obscured, DuplicatePayload,
}

public sealed record SpatialHallCrackedTrayResult(SpatialHallCrackedTrayStatus Status, SpatialHallCrackedTrayView? View = null);

/// <summary>Optional first-Hall scene, entirely separate from the preview brooch and the legacy graph.</summary>
public sealed class SpatialRunHallCrackedTray(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, IOutboxWriter outbox, TimeProvider time)
{
    private sealed record Reading(SpatialHallCrackedTrayView? View);

    public async Task<SpatialHallCrackedTrayView?> ReadAsync(SpatialRunScope scope, CancellationToken ct)
    {
        if (layout.Hall.CrackedTrayServant is not { } site) return null;
        var reading = await transactions.ExecuteAsync(scope, (run, _, _) =>
            Task.FromResult(new Reading(run.HasSpatialHallCrackedTray && run.Status == RunStatus.Active
                ? View(run, site) : null)), ct);
        return reading?.View;
    }

    public async Task<SpatialHallCrackedTrayResult> ChooseAsync(SpatialRunScope scope, SpatialHallCrackedTrayOrder order,
        CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision < 0 || order.ExpectedMovementRevision < 0
            || order.ExpectedGeometryRevision < 1 || !Run.IsSpatialHallCrackedTrayChoice(order.ChoiceId))
            return new(SpatialHallCrackedTrayStatus.BadRequest);
        return await transactions.ExecuteAsync(scope, (run, snapshot, token) => ChooseLockedAsync(scope, run, snapshot, order, token), ct)
            ?? new(SpatialHallCrackedTrayStatus.NotFound);
    }

    private async Task<SpatialHallCrackedTrayResult> ChooseLockedAsync(SpatialRunScope scope, Run run,
        SpatialPreviewSession? snapshot, SpatialHallCrackedTrayOrder order, CancellationToken ct)
    {
        var profile = layout.Hall;
        if (!run.HasSpatialHallCrackedTray || profile.CrackedTrayServant is not { } site)
            return new(SpatialHallCrackedTrayStatus.NotFound);

        var receipt = new SpatialHallCrackedTrayReceipt(order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision, order.ChoiceId!);
        if (run.GetSpatialHallCrackedTrayReceipt() is { } recorded)
        {
            if (recorded.RequestId == receipt.RequestId)
                return recorded == receipt ? new(SpatialHallCrackedTrayStatus.Replayed, View(run, site))
                    : new(SpatialHallCrackedTrayStatus.DuplicatePayload);
            return new(SpatialHallCrackedTrayStatus.Resolved, View(run, site));
        }

        if (!run.CanChooseSpatialHallCrackedTray) return new(SpatialHallCrackedTrayStatus.Busy, View(run, site));
        if (run.Revision != receipt.ExpectedRunRevision) return new(SpatialHallCrackedTrayStatus.StaleRun, View(run, site));
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallCrackedTrayStatus.NotArrived);
        if (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision
            || receipt.ExpectedGeometryRevision != profile.GeometryRevision)
            return new(SpatialHallCrackedTrayStatus.StaleGeometry);
        if (snapshot.MovementRevision != receipt.ExpectedMovementRevision)
            return new(SpatialHallCrackedTrayStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == receipt.RequestId)
            || run.GetSpatialHallRestReceipt()?.RequestId == receipt.RequestId
            || Enum.GetValues<SpatialHallGateAction>().Any(action => run.GetSpatialHallGateReceipt(action)?.RequestId == receipt.RequestId))
            return new(SpatialHallCrackedTrayStatus.DuplicatePayload);

        var now = time.GetUtcNow();
        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, now);
        if (!position.HasArrived) return new(SpatialHallCrackedTrayStatus.NotArrived);
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return new(SpatialHallCrackedTrayStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor))
            return new(SpatialHallCrackedTrayStatus.Obscured);

        run.RecordSpatialHallCrackedTrayChoice(receipt);
        await ServantRelationship.StageVerifiedChoiceAsync(outbox, run, receipt.ChoiceId, now, ct);
        await runs.UpdateAsync(run, ct);
        return new(SpatialHallCrackedTrayStatus.Applied, View(run, site));
    }

    private static SpatialHallCrackedTrayView View(Run run, SpatialPreviewSite site)
    {
        var receipt = run.GetSpatialHallCrackedTrayReceipt();
        var authored = HallCrackedTray.DescribeChoice(receipt?.ChoiceId);
        return new("plateau-fele", site.Anchor, site.RangeInWorldUnits, run.Revision,
            receipt is not null ? SpatialHallCrackedTrayState.Resolved
                : run.CanChooseSpatialHallCrackedTray ? SpatialHallCrackedTrayState.Available : SpatialHallCrackedTrayState.Busy,
            new(authored.ResolutionKind.ToString(), authored.Title, authored.Description, authored.RequiresPlayerChoice,
                authored.Choices, authored.NarrativeFragments),
            receipt is null ? null : ChosenEventOptionResultDto.FromResult(HallCrackedTray.Choose(receipt.ChoiceId)));
    }
}
