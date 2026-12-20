using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallGroundLootOrder(
    Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision,
    Guid GroundItemId, Guid? HeldItemId = null);

public sealed record SpatialHallGroundLootView(
    string SiteId, SpatialCell ApproachCell, double Range, bool CanInteract, long RunRevision,
    IReadOnlyCollection<GroundItemDto> Items);

public enum SpatialHallGroundLootStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, StaleRun, StaleMovement, StaleGeometry, NotArrived, OutOfRange,
    Obscured, DuplicatePayload, ItemNotFound, ReplacementUnavailable, BagFull,
}

public sealed record SpatialHallGroundLootResult(SpatialHallGroundLootStatus Status,
    SpatialHallGroundLootView? View = null, RunDto? Run = null);

/// <summary>Room-local battle reward overflow; no economy or progression side effects.</summary>
public sealed class SpatialRunHallGroundLoot(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, TimeProvider time, ISpatialRunPalierLayout? landing = null)
{
    private const string PileId = "butin-du-veilleur";
    private static readonly Leds.GameEngine.Domain.Nodes.NodeId[] Sites =
        [SpatialRunHallCombatStart.WatcherSiteId, ..Enumerable.Range(0,5).Select(SpatialPatrol.Site)];

    private SpatialPreviewLayout Profile(Run run) => run.CurrentRoom.IsPalier ? landing!.Palier : layout.Hall;
    private static SpatialPreviewSite? Pile(Run run, SpatialPreviewLayout profile) =>
        run.CurrentRoom.IsPalier ? new SpatialPreviewSite(profile.Entry, 1) : profile.Watcher;
    private sealed record Reading(SpatialHallGroundLootView? View);

    public async Task<SpatialHallGroundLootView?> ReadAsync(SpatialRunScope scope, CancellationToken ct)
    {
        var reading = await transactions.ExecuteAsync<Reading>(scope with { OrdinaryBattle = true }, (run, snapshot, _) =>
        {
            var profile = Profile(run);
            return Task.FromResult(new Reading(Pile(run, profile) is { } site
                ? BuildView(scope, run, snapshot, profile, site) : null));
        }, ct);
        return reading?.View;
    }

    public async Task<SpatialHallGroundLootResult> ActAsync(SpatialRunScope scope, SpatialHallGroundLootOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision is < 0 or long.MaxValue
            || order.ExpectedMovementRevision < 0 || order.ExpectedGeometryRevision < 1
            || order.GroundItemId == Guid.Empty || order.HeldItemId == Guid.Empty || order.HeldItemId == order.GroundItemId)
            return new(SpatialHallGroundLootStatus.BadRequest);

        return await transactions.ExecuteAsync(scope with { OrdinaryBattle = true },
            (run, snapshot, token) => ApplyLockedAsync(scope, run, snapshot, order, token), ct)
            ?? new(SpatialHallGroundLootStatus.NotFound);
    }

    private async Task<SpatialHallGroundLootResult> ApplyLockedAsync(SpatialRunScope scope, Run run,
        SpatialPreviewSession? snapshot, SpatialHallGroundLootOrder order, CancellationToken ct)
    {
        var profile = Profile(run);
        var Site = Sites.FirstOrDefault(id => run.GetSpatialHallGroundLootFingerprint(id, order.RequestId) != null ||
            run.GetSpatialHallGroundLoot(id).Any(item => item.Id.Value == order.GroundItemId), Sites[0]);
        if (Pile(run, profile) is not { } site) return new(SpatialHallGroundLootStatus.NotFound);

        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(order)));
        if (run.GetSpatialHallGroundLootFingerprint(Site, order.RequestId) is { } previous)
            return previous == fingerprint ? Success(SpatialHallGroundLootStatus.Replayed)
                : new(SpatialHallGroundLootStatus.DuplicatePayload);
        if (!run.CanRecoverSpatialHallLoot) return new(SpatialHallGroundLootStatus.Busy);
        if (run.Revision != order.ExpectedRunRevision) return new(SpatialHallGroundLootStatus.StaleRun, View());
        if (order.ExpectedGeometryRevision != profile.GeometryRevision
            || snapshot is not null && (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision))
            return new(SpatialHallGroundLootStatus.StaleGeometry);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallGroundLootStatus.NotArrived);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision)
            return new(SpatialHallGroundLootStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == order.RequestId)
            || run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, Site)?.RequestId == order.RequestId
            || run.GetSpatialHallTurnFingerprint(Site, order.RequestId) is not null
            || run.GetSpatialHallRewardClaim(Site)?.RequestId == order.RequestId)
            return new(SpatialHallGroundLootStatus.DuplicatePayload);

        if (Proximity(snapshot, profile, site, time.GetUtcNow()) is { } unavailable)
            return new(unavailable);

        var mutation = run.RecoverSpatialHallGroundLoot(Site, new(order.GroundItemId),
            order.HeldItemId is { } held ? new RunItemId(held) : null, order.RequestId, fingerprint);
        if (mutation == SpatialHallGroundLootMutation.Applied)
        {
            await runs.UpdateAsync(run, ct);
            return Success(SpatialHallGroundLootStatus.Applied);
        }
        var status = mutation switch
        {
            SpatialHallGroundLootMutation.Busy => SpatialHallGroundLootStatus.Busy,
            SpatialHallGroundLootMutation.BagFull => SpatialHallGroundLootStatus.BagFull,
            SpatialHallGroundLootMutation.ItemNotFound => SpatialHallGroundLootStatus.ItemNotFound,
            SpatialHallGroundLootMutation.ReplacementUnavailable => SpatialHallGroundLootStatus.ReplacementUnavailable,
            _ => throw new InvalidOperationException("Unknown ground loot outcome.")
        };
        return new(status, View());

        SpatialHallGroundLootView View() => BuildView(scope, run, snapshot, profile, site);
        SpatialHallGroundLootResult Success(SpatialHallGroundLootStatus status) => new(status, View(), RunDto.FromDomain(run));
    }

    private SpatialHallGroundLootView BuildView(SpatialRunScope scope, Run run, SpatialPreviewSession? snapshot,
        SpatialPreviewLayout profile, SpatialPreviewSite site)
    {
        var items = Sites.SelectMany(run.GetSpatialHallGroundLoot).Select(GroundItemDto.FromDomain).ToArray();
        var canInteract = items.Length > 0 && run.CanRecoverSpatialHallLoot && snapshot is not null
            && snapshot.OwnerId == scope.OwnerId && snapshot.RoomInstanceId == scope.RoomId
            && snapshot.LayoutKey == profile.Key && snapshot.GeometryRevision == profile.GeometryRevision
            && Proximity(snapshot, profile, site, time.GetUtcNow()) is null;
        return new(PileId, site.Anchor, site.RangeInWorldUnits, canInteract, run.Revision, items);
    }

    private static SpatialHallGroundLootStatus? Proximity(SpatialPreviewSession snapshot, SpatialPreviewLayout profile,
        SpatialPreviewSite site, DateTimeOffset now)
    {
        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, now);
        if (!position.HasArrived) return SpatialHallGroundLootStatus.NotArrived;
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return SpatialHallGroundLootStatus.OutOfRange;
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor)) return SpatialHallGroundLootStatus.Obscured;
        return null;
    }
}
