using System.Globalization;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Runs;

public enum SpatialPalaceLandmark { First, Second }

public sealed record SpatialPalaceDiscoveryReceipt(SpatialPalaceLandmark Landmark, Guid RequestId,
    long ExpectedRunRevision, long ExpectedMovementRevision, int ExpectedGeometryRevision);

public sealed partial class Run
{
    private const string SpatialPalaceDiscoveryPrefix = "spatial.palace.discovery.v1:";
    private string CurrentPalaceDiscoveryPrefix => $"{SpatialPalaceDiscoveryPrefix}{CurrentRoomId.Value:N}:";

    public bool CanUseSpatialPalace => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal
        && GeneratorVersion == Room.InfiniteWayLayout && (CurrentRoom.IsEntranceHall || CurrentRoom.IsPalier)
        && IsAtSafePoint && !CurrentRoom.CurrentNodeId.HasValue;

    public int SpatialPalaceDiscoveryDepth => ReadSpatialPalaceDiscoveries().Select(receipt => receipt.Landmark).Distinct().Count();

    public IReadOnlyCollection<SpatialPalaceDiscoveryReceipt> ReadSpatialPalaceDiscoveries()
    {
        if (ExplorationMode != ExplorationMode.Spatial) return [];
        var prefix = CurrentPalaceDiscoveryPrefix;
        return _memoryFragments.Where(fragment => fragment.StartsWith(prefix, StringComparison.Ordinal))
            .Select(fragment => DecodePalaceDiscovery(fragment[prefix.Length..])).ToArray();
    }

    public void RecordSpatialPalaceDiscovery(SpatialPalaceDiscoveryReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanUseSpatialPalace || !Enum.IsDefined(receipt.Landmark) || receipt.RequestId == Guid.Empty
            || receipt.ExpectedRunRevision != Revision || receipt.ExpectedMovementRevision < 0
            || receipt.ExpectedGeometryRevision < 1 || ReadSpatialPalaceDiscoveries().Any(previous =>
                previous.Landmark == receipt.Landmark || previous.RequestId == receipt.RequestId))
            throw new DomainException("Cette découverte du Palais n’est plus disponible.");

        _memoryFragments.Add(FormattableString.Invariant(
            $"{CurrentPalaceDiscoveryPrefix}{(int)receipt.Landmark}:{receipt.RequestId:N}:{receipt.ExpectedRunRevision}:{receipt.ExpectedMovementRevision}:{receipt.ExpectedGeometryRevision}"));
    }

    private static SpatialPalaceDiscoveryReceipt DecodePalaceDiscovery(string value)
    {
        var fields = value.Split(':');
        if (fields.Length != 5 || !int.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out var landmark)
            || !Enum.IsDefined((SpatialPalaceLandmark)landmark)
            || !Guid.TryParseExact(fields[1], "N", out var requestId) || requestId == Guid.Empty
            || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var revision)
            || !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var movement)
            || !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var geometry) || geometry < 1)
            throw new InvalidOperationException("The saved spatial Palace discovery receipt is invalid.");

        return new((SpatialPalaceLandmark)landmark, requestId, revision, movement, geometry);
    }
}
