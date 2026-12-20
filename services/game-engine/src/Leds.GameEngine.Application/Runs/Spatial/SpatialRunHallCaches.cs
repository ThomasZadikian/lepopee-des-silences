using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallCacheAnchor(string AnchorId, SpatialCell Cell);

public sealed record SpatialHallCacheOrder(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision);

public enum SpatialHallCacheState { Available, Collected }

public sealed record SpatialHallCacheEntry(string AnchorId, SpatialCell Cell, double Range, int Amount, SpatialHallCacheState State);

public sealed record SpatialHallCachesView(long RunRevision, IReadOnlyList<SpatialHallCacheEntry> Caches);

public enum SpatialHallCacheStatus
{
    Applied, Replayed, NotFound, BadRequest, Busy, Collected, StaleRun, StaleMovement, StaleGeometry,
    NotArrived, OutOfRange, Obscured, DuplicatePayload,
}

public sealed record SpatialHallCacheResult(SpatialHallCacheStatus Status, SpatialHallCachesView? View = null);

/// <summary>First-Hall authored ground caches; no graph node, bag item or direct wallet write.</summary>
public sealed class SpatialRunHallCaches(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, IOutboxWriter outbox, TimeProvider time)
{
    private const double Range = 0.75;
    private const int Amount = Run.HallTreasurePalaceShards;

    public Task<SpatialHallCachesView?> ReadAsync(SpatialRunScope scope, CancellationToken ct) =>
        transactions.ExecuteAsync(scope, (run, _, _) =>
            Task.FromResult(run.HasSpatialHallCaches && run.Status == RunStatus.Active
                ? View(run, Placements(run, layout.Hall), run.GetSpatialHallCacheReceipts()) : null!), ct);

    public async Task<SpatialHallCacheResult> CollectAsync(SpatialRunScope scope, string anchorId,
        SpatialHallCacheOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision is < 0 or long.MaxValue
            || order.ExpectedMovementRevision < 0 || order.ExpectedGeometryRevision < 1)
            return new(SpatialHallCacheStatus.BadRequest);

        return await transactions.ExecuteAsync(scope, (run, snapshot, token) =>
            CollectLockedAsync(scope, run, snapshot, anchorId, order, token), ct) ?? new(SpatialHallCacheStatus.NotFound);
    }

    private async Task<SpatialHallCacheResult> CollectLockedAsync(SpatialRunScope scope, Run run,
        SpatialPreviewSession? snapshot, string anchorId, SpatialHallCacheOrder order, CancellationToken ct)
    {
        var profile = layout.Hall;
        if (!run.HasSpatialHallCaches) return new(SpatialHallCacheStatus.NotFound);
        var placements = Placements(run, profile);
        var anchor = placements.SingleOrDefault(cache => cache.AnchorId == anchorId);
        if (anchor is null) return new(SpatialHallCacheStatus.NotFound);

        var receipt = new SpatialHallCacheReceipt(anchor.AnchorId, order.RequestId, order.ExpectedRunRevision,
            order.ExpectedMovementRevision, order.ExpectedGeometryRevision);
        var recorded = run.GetSpatialHallCacheReceipts();
        if (recorded.SingleOrDefault(entry => entry.RequestId == receipt.RequestId) is { } previous)
            return previous == receipt ? new(SpatialHallCacheStatus.Replayed, View(run, placements, recorded))
                : new(SpatialHallCacheStatus.DuplicatePayload);
        if (recorded.Any(entry => entry.AnchorId == receipt.AnchorId))
            return new(SpatialHallCacheStatus.Collected, View(run, placements, recorded));
        if (!run.CanCollectSpatialHallCache) return new(SpatialHallCacheStatus.Busy);
        if (run.Revision != receipt.ExpectedRunRevision)
            return new(SpatialHallCacheStatus.StaleRun, View(run, placements, recorded));
        if (receipt.ExpectedGeometryRevision != profile.GeometryRevision
            || snapshot is not null && (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision))
            return new(SpatialHallCacheStatus.StaleGeometry);
        if (snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId)
            return new(SpatialHallCacheStatus.NotArrived);
        if (snapshot.MovementRevision != receipt.ExpectedMovementRevision)
            return new(SpatialHallCacheStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == receipt.RequestId)
            || run.GetSpatialHallRestReceipt()?.RequestId == receipt.RequestId
            || run.GetSpatialHallCrackedTrayReceipt()?.RequestId == receipt.RequestId
            || Enum.GetValues<SpatialHallGateAction>().Any(action => run.GetSpatialHallGateReceipt(action)?.RequestId == receipt.RequestId))
            return new(SpatialHallCacheStatus.DuplicatePayload);

        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!position.HasArrived) return new(SpatialHallCacheStatus.NotArrived);
        var dx = position.LastReachedCell.Column - anchor.Cell.Column;
        var dz = position.LastReachedCell.Row - anchor.Cell.Row;
        var range = Range / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return new(SpatialHallCacheStatus.OutOfRange);
        if (!profile.Grid.HasLineOfSight(position.LastReachedCell, anchor.Cell)) return new(SpatialHallCacheStatus.Obscured);

        run.RecordSpatialHallCache(receipt);
        // The reused integration contract calls this field NodeId, but it is a durable credit ID.
        // No domain NodeId is created; Player's existing deduplication remains unchanged.
        await outbox.WriteAsync(new HallTreasurePalaceShardsIntegrationEvent(
            CreditId(run.Id.Value, run.CurrentRoomId.Value, anchor.AnchorId), run.Id.Value, run.PlayerId, Amount), ct);
        await runs.UpdateAsync(run, ct);
        return new(SpatialHallCacheStatus.Applied, View(run, placements, run.GetSpatialHallCacheReceipts()));
    }

    private static IReadOnlyList<SpatialHallCacheAnchor> Placements(Run run, SpatialPreviewLayout profile)
    {
        var anchors = profile.CacheAnchors;
        if (anchors is null || anchors.Count < 5) return [];
        var seed = $"infinite-way:spatial-hall-cache-placement:v1:{run.Id.Value:N}:{run.CurrentRoomId.Value:N}";
        var count = 2 + (Hash(seed)[0] & 3);
        return anchors.OrderBy(anchor => BinaryPrimitives.ReadUInt64BigEndian(Hash($"{seed}:{anchor.AnchorId}")))
            .ThenBy(anchor => anchor.AnchorId, StringComparer.Ordinal).Take(count).ToArray();
    }

    private static SpatialHallCachesView View(Run run, IReadOnlyList<SpatialHallCacheAnchor> placements,
        IReadOnlyCollection<SpatialHallCacheReceipt> recorded) =>
        new(run.Revision, placements.Select(anchor => new SpatialHallCacheEntry(anchor.AnchorId, anchor.Cell, Range, Amount,
            recorded.Any(entry => entry.AnchorId == anchor.AnchorId) ? SpatialHallCacheState.Collected : SpatialHallCacheState.Available)).ToArray());

    private static Guid CreditId(Guid runId, Guid roomId, string anchorId)
    {
        var bytes = Hash($"infinite-way:spatial-hall-cache-credit:v1:{runId:N}:{roomId:N}:{anchorId}").AsSpan(0, 16);
        // Version 8 (application-specific) UUID with RFC variant.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
