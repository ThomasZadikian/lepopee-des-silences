using System.Globalization;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Runs;

public sealed record SpatialHallCacheReceipt(string AnchorId, Guid RequestId, long ExpectedRunRevision,
    long ExpectedMovementRevision, int ExpectedGeometryRevision);

public sealed partial class Run
{
    private string SpatialHallCachePrefix => $"{SpatialHallEncounterPrefix}{CurrentRoomId.Value:N}:cache:";

    public bool HasSpatialHallCaches => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal
        && GeneratorVersion == Room.InfiniteWayLayout && CurrentRoomIndex == 0 && CurrentRoom.IsEntranceHall;

    public bool CanCollectSpatialHallCache => HasSpatialHallCaches && Status == RunStatus.Active
        && CurrentRoom.State == RoomState.Active && !CurrentRoom.CurrentNodeId.HasValue
        && !HasActiveCombat && !HasPendingRewardOffer;

    public IReadOnlyCollection<SpatialHallCacheReceipt> GetSpatialHallCacheReceipts()
    {
        var prefix = SpatialHallCachePrefix;
        return _memoryFragments.Where(fragment => fragment.StartsWith(prefix, StringComparison.Ordinal))
            .Select(fragment => ReadSpatialHallCacheReceipt(fragment[prefix.Length..])).ToArray();
    }

    /// <summary>Records a one-use authored cache after the spatial authority checks the selected placement and movement.</summary>
    public void RecordSpatialHallCache(SpatialHallCacheReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanCollectSpatialHallCache || !IsSpatialHallCacheAnchorId(receipt.AnchorId)
            || receipt.RequestId == Guid.Empty || receipt.ExpectedRunRevision != Revision
            || receipt.ExpectedMovementRevision < 0 || receipt.ExpectedGeometryRevision < 1
            || GetSpatialHallCacheReceipts().Any(recorded =>
                recorded.AnchorId == receipt.AnchorId || recorded.RequestId == receipt.RequestId))
            throw new DomainException("Cette cache d’éclats n’est plus disponible.");

        _memoryFragments.Add(FormattableString.Invariant(
            $"{SpatialHallCachePrefix}{receipt.AnchorId}:{receipt.RequestId:N}:{receipt.ExpectedRunRevision}:{receipt.ExpectedMovementRevision}:{receipt.ExpectedGeometryRevision}"));
    }

    public static bool IsSpatialHallCacheAnchorId(string? key) => key is { Length: > 0 and <= 32 }
        && key.All(value => value is >= 'a' and <= 'z' or >= '0' and <= '9' or '-');

    private static SpatialHallCacheReceipt ReadSpatialHallCacheReceipt(string value)
    {
        var fields = value.Split(':');
        if (fields.Length != 5 || !IsSpatialHallCacheAnchorId(fields[0])
            || !Guid.TryParseExact(fields[1], "N", out var requestId) || requestId == Guid.Empty
            || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var runRevision)
            || !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var movementRevision)
            || !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var geometryRevision)
            || geometryRevision < 1)
            throw new InvalidOperationException("The saved spatial Hall cache receipt is invalid.");
        return new(fields[0], requestId, runRevision, movementRevision, geometryRevision);
    }
}
