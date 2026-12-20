using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public enum SpatialPreviewStatus
{
    Ok, NotFound, BadRequest, StaleRevision, StaleGeometry, DuplicatePayload, Unreachable, Busy,
    StaleInteractionRevision, NotArrived, OutOfRange, Obscured, InvalidInteractionState,
}

public readonly record struct SpatialPreviewResult(SpatialPreviewStatus Status, SpatialPreviewView? View = null);

/// <summary>Server-authoritative walking in the persistent Hall laboratory. Nothing in this
/// service creates a normal run, resolves a node, deducts currency or stages a reward.</summary>
public sealed class SpatialHallPreviewService(ISpatialHallPreviewStore store, ISpatialHallPreviewLayout layout, TimeProvider time)
{
    private const int Attempts = 3;
    private const int ReceiptLimit = 16;
    private const int MaxSavedPath = 512;
    private const double Speed = 3;

    public Task<SpatialPreviewResult> OpenAsync(Guid ownerId, CancellationToken cancellationToken) =>
        OpenCoreAsync(ownerId, null, cancellationToken);

    internal Task<SpatialPreviewResult> OpenBoundAsync(Guid ownerId, Guid roomInstanceId, CancellationToken cancellationToken) =>
        OpenCoreAsync(ownerId, roomInstanceId, cancellationToken);

    private async Task<SpatialPreviewResult> OpenCoreAsync(Guid ownerId, Guid? boundRoomId, CancellationToken cancellationToken)
    {
        if (ownerId == Guid.Empty || boundRoomId == Guid.Empty)
            return new(SpatialPreviewStatus.NotFound);

        var profile = layout.Hall;
        var current = await store.ReadAsync(ownerId, cancellationToken);
        if (current is not null)
            return AttachedView(current);

        var session = new SpatialPreviewSession(ownerId, boundRoomId ?? Guid.NewGuid(), profile.Key,
            profile.GeometryRevision, StorageRevision: 0, MovementRevision: 0, profile.Entry, null, []);
        if (await store.TryCreateAsync(session, cancellationToken))
            return ReadView(session, profile);

        current = await store.ReadAsync(ownerId, cancellationToken);
        return current is null ? new(SpatialPreviewStatus.Busy) : AttachedView(current);

        SpatialPreviewResult AttachedView(SpatialPreviewSession existing) =>
            !boundRoomId.HasValue || existing.RoomInstanceId == boundRoomId.Value
                ? ReadView(existing, profile) : new(SpatialPreviewStatus.NotFound);
    }

    public async Task<SpatialPreviewResult> ReadAsync(Guid ownerId, Guid roomInstanceId, CancellationToken cancellationToken)
    {
        if (ownerId == Guid.Empty)
            return new(SpatialPreviewStatus.NotFound);

        var current = await store.ReadAsync(ownerId, cancellationToken);
        return current is null || current.RoomInstanceId != roomInstanceId
            ? new(SpatialPreviewStatus.NotFound) : ReadView(current, layout.Hall);
    }

    public async Task<SpatialPreviewResult> ExecuteAsync(Guid ownerId, SpatialPreviewOrder order,
        CancellationToken cancellationToken)
    {
        if (ownerId == Guid.Empty)
            return new(SpatialPreviewStatus.NotFound);
        if (order.RequestId == Guid.Empty || order.RoomInstanceId == Guid.Empty
            || order.ExpectedRevision < 0 || order.ExpectedGeometryRevision < 1
            || (order.Target is null) == (order.StopMovementId is null) || order.StopMovementId == Guid.Empty)
            return new(SpatialPreviewStatus.BadRequest);

        var profile = layout.Hall;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var current = await store.ReadAsync(ownerId, cancellationToken);
            if (current is null || current.RoomInstanceId != order.RoomInstanceId)
                return new(SpatialPreviewStatus.NotFound);

            var cached = current.Receipts.FirstOrDefault(receipt => receipt.Order.RequestId == order.RequestId);
            if (cached is not null)
                return cached.Order == order
                    ? new(SpatialPreviewStatus.Ok, cached.View)
                    : new(SpatialPreviewStatus.DuplicatePayload);
            if (current.InteractionReceipts?.Any(receipt => receipt.Order.RequestId == order.RequestId) == true)
                return new(SpatialPreviewStatus.DuplicatePayload);
            if (!Matches(current, profile))
                return new(SpatialPreviewStatus.StaleGeometry);

            var now = time.GetUtcNow();
            var state = Restore(current, profile);
            var result = order.Target is { } target
                ? state.Move(target, order.RequestId, now, order.ExpectedRevision, order.ExpectedGeometryRevision)
                : state.Stop(order.StopMovementId!.Value, now, order.ExpectedRevision, order.ExpectedGeometryRevision);

            var error = result.Result switch
            {
                SpatialMovementResult.StaleRevision => SpatialPreviewStatus.StaleRevision,
                SpatialMovementResult.StaleGeometry => SpatialPreviewStatus.StaleGeometry,
                SpatialMovementResult.Unreachable => SpatialPreviewStatus.Unreachable,
                SpatialMovementResult.InvalidMovementId => SpatialPreviewStatus.DuplicatePayload,
                _ => SpatialPreviewStatus.Ok,
            };
            if (error != SpatialPreviewStatus.Ok)
                return new(error);

            var nextState = result.State;
            if (nextState.ActiveWalk is { Cells.Count: > MaxSavedPath })
                return new(SpatialPreviewStatus.Unreachable);
            if (current.Patrol is { Pending: true } && state.Project(now).HasArrived)
                return new(SpatialPreviewStatus.Ok, Project(current, state, now));

            if (nextState.Revision != state.Revision)
            {
                var patrol = current.Patrol?.Travelled(current.Walk, nextState.StableCell, profile);
                if (nextState.ActiveWalk is { } planned)
                {
                    var stop = patrol?.StopAt(planned.Cells, profile) ?? -1;
                    if (stop > 0) patrol = patrol! with { Pending = true };
                    nextState = SpatialMovementState.Restore(profile.Grid, nextState.StableCell, profile.GeometryRevision,
                        profile.CellSize, (order.Sprint ? Speed * 1.65 : Speed) / profile.WorldScale, nextState.Revision, order.RequestId,
                        stop > 0 ? planned.Cells.Take(stop + 1).ToArray() : planned.Cells, now);
                }
                current = current with { Patrol = patrol };
            }
            var view = Project(current, nextState, now);
            if (result.Result == SpatialMovementResult.ObsoleteStop)
                return new(SpatialPreviewStatus.Ok, view);

            // Store even a successful same-cell reply so a retry of this request cannot create
            // walking after another command. The storage and navigation revisions are distinct.
            var receipt = new SpatialPreviewReceipt(order, view);
            var next = current with {
                StorageRevision = checked(current.StorageRevision + 1),
                MovementRevision = nextState.Revision,
                StableCell = nextState.StableCell,
                Walk = view.Walk,
                Receipts = [..current.Receipts.TakeLast(ReceiptLimit - 1), receipt],
            };
            if (await store.TrySaveAsync(next, current.StorageRevision, cancellationToken))
                return new(SpatialPreviewStatus.Ok, view);
            // Do not retry a command against a new movement revision: the next read will
            // return the original receipt (same request) or a revision conflict (different one).
        }

        return new(SpatialPreviewStatus.Busy);
    }

    public async Task<SpatialPreviewResult> InteractAsync(Guid ownerId, SpatialPreviewInteractionOrder order,
        CancellationToken cancellationToken)
    {
        if (ownerId == Guid.Empty)
            return new(SpatialPreviewStatus.NotFound);
        if (order.RequestId == Guid.Empty || order.RoomInstanceId == Guid.Empty
            || order.ExpectedRevision < 0 || order.ExpectedGeometryRevision < 1 || order.ExpectedInteractionRevision < 0
            || order.Action is not ("accept" or "decline" or "take" or "return"))
            return new(SpatialPreviewStatus.BadRequest);

        var profile = layout.Hall;
        var site = order.Action == "take" ? profile.BroochConsole : profile.BroochServant;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var current = await store.ReadAsync(ownerId, cancellationToken);
            if (current is null || current.RoomInstanceId != order.RoomInstanceId)
                return new(SpatialPreviewStatus.NotFound);

            var cached = current.InteractionReceipts?.FirstOrDefault(receipt => receipt.Order.RequestId == order.RequestId);
            if (cached is not null)
                return cached.Order == order
                    ? new(SpatialPreviewStatus.Ok, cached.View)
                    : new(SpatialPreviewStatus.DuplicatePayload);
            if (current.Receipts.Any(receipt => receipt.Order.RequestId == order.RequestId))
                return new(SpatialPreviewStatus.DuplicatePayload);

            if (!Matches(current, profile) || order.ExpectedGeometryRevision != current.GeometryRevision)
                return new(SpatialPreviewStatus.StaleGeometry);
            if (order.ExpectedRevision != current.MovementRevision)
                return new(SpatialPreviewStatus.StaleRevision);
            if (order.ExpectedInteractionRevision != current.InteractionRevision)
                return new(SpatialPreviewStatus.StaleInteractionRevision);
            if (site is null)
                return new(SpatialPreviewStatus.NotFound);

            var now = time.GetUtcNow();
            var state = Restore(current, profile);
            var position = state.Project(now);
            if (!position.HasArrived)
                return new(SpatialPreviewStatus.NotArrived);
            var rangeInCells = site.RangeInWorldUnits / profile.CellSize;
            var dx = position.LastReachedCell.Column - site.Anchor.Column;
            var dy = position.LastReachedCell.Row - site.Anchor.Row;
            if (dx * dx + dy * dy > rangeInCells * rangeInCells)
                return new(SpatialPreviewStatus.OutOfRange);
            if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor))
                return new(SpatialPreviewStatus.Obscured);

            var stage = (current.BroochStage, order.Action) switch
            {
                (SpatialBroochStages.Unoffered, "accept") => SpatialBroochStages.Looking,
                (SpatialBroochStages.Unoffered, "decline") => SpatialBroochStages.Declined,
                (SpatialBroochStages.Looking, "take") => SpatialBroochStages.Found,
                (SpatialBroochStages.Found, "return") => SpatialBroochStages.Returned,
                _ => null,
            };
            if (stage is null)
                return new(SpatialPreviewStatus.InvalidInteractionState);

            var next = current with {
                StorageRevision = checked(current.StorageRevision + 1),
                BroochStage = stage,
                InteractionRevision = checked(current.InteractionRevision + 1),
            };
            var view = Project(next, state, now);
            next = next with {
                InteractionReceipts = [
                    ..(current.InteractionReceipts ?? []).TakeLast(ReceiptLimit - 1),
                    new SpatialPreviewInteractionReceipt(order, view),
                ],
            };

            if (await store.TrySaveAsync(next, current.StorageRevision, cancellationToken))
                return new(SpatialPreviewStatus.Ok, view);
            // A concurrent request either committed this exact receipt or invalidated a revision.
        }

        return new(SpatialPreviewStatus.Busy);
    }

    private SpatialPreviewResult ReadView(SpatialPreviewSession current, SpatialPreviewLayout profile) =>
        ReadSnapshot(current, profile, time.GetUtcNow());

    internal static SpatialPreviewResult ReadSnapshot(SpatialPreviewSession current, SpatialPreviewLayout profile, DateTimeOffset now) =>
        Matches(current, profile)
            ? new(SpatialPreviewStatus.Ok, Project(current, Restore(current, profile), now))
            : new(SpatialPreviewStatus.StaleGeometry);

    private static bool Matches(SpatialPreviewSession current, SpatialPreviewLayout profile) =>
        current.LayoutKey == profile.Key && current.GeometryRevision == profile.GeometryRevision;

    internal static SpatialWalkProjection ReadPosition(
        SpatialPreviewSession current, SpatialPreviewLayout profile, DateTimeOffset now) =>
        Restore(current, profile).Project(now);

    private static SpatialMovementState Restore(SpatialPreviewSession current, SpatialPreviewLayout profile) =>
        current.Walk is { } walk
            ? SpatialMovementState.Restore(profile.Grid, current.StableCell, profile.GeometryRevision,
                profile.CellSize, walk.Speed > 0 ? walk.Speed : Speed, current.MovementRevision, walk.MovementId, walk.Path, walk.StartedAtUtc)
            : SpatialMovementState.At(profile.Grid, current.StableCell, profile.GeometryRevision,
                profile.CellSize, Speed, current.MovementRevision);

    private static SpatialPreviewView Project(SpatialPreviewSession snapshot, SpatialMovementState state,
        DateTimeOffset now)
    {
        var point = state.Project(now);
        var walk = state.ActiveWalk is { } active
            ? new SpatialPreviewWalk(state.MovementId!.Value, active.StartsAtUtc, [..active.Cells], state.Speed) : null;
        return new(snapshot.RoomInstanceId, snapshot.LayoutKey, state.GeometryRevision, state.Revision,
            point.LastReachedCell, point.Column, point.Row, point.HasArrived, now, walk,
            snapshot.BroochStage, snapshot.InteractionRevision, point.HasArrived && snapshot.Patrol?.Pending == true,
            snapshot.Patrol is { } p ? p.Limit - p.Used : null);
    }
}
