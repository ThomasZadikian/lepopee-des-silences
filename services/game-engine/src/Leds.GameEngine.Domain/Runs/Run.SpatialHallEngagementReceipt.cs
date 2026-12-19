using System.Globalization;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    public SpatialHallEngagementReceipt? GetSpatialHallEngagementReceipt(RoomId roomId, NodeId siteId)
    {
        var prefix = SpatialHallSitePrefix(roomId, siteId) + "start:";
        var stored = _memoryFragments.SingleOrDefault(fragment => fragment.StartsWith(prefix, StringComparison.Ordinal));
        if (stored is null) return null;

        var fields = stored[prefix.Length..].Split(':');
        if (fields.Length != 5 || !Guid.TryParseExact(fields[0], "N", out var requestId) || requestId == Guid.Empty
            || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var runRevision)
            || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var movementRevision)
            || !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var geometryRevision)
            || geometryRevision < 1 || !Guid.TryParseExact(fields[4], "N", out var combat) || combat == Guid.Empty)
            throw new InvalidOperationException("The saved spatial engagement receipt is invalid.");

        return new(requestId, runRevision, movementRevision, geometryRevision, new CombatId(combat));
    }

    /// <summary>Records the start with its combat, before committing either of them.</summary>
    public void RecordSpatialHallEngagement(NodeId siteId, SpatialHallEngagementReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (receipt.RequestId == Guid.Empty || receipt.ExpectedRunRevision != Revision
            || receipt.ExpectedMovementRevision < 0 || receipt.ExpectedGeometryRevision < 1
            || _activeTacticalCombat is not { } combat || ActiveCombatId != combat.Id
            || combat.Id != receipt.CombatId || combat.NodeId != siteId || combat.RoomId != CurrentRoomId
            || !_memoryFragments.Contains(SpatialHallActiveReceipt(combat))
            || GetSpatialHallEngagementReceipt(combat.RoomId, siteId) is not null)
            throw new DomainException("Le reçu ne correspond pas au démarrage d’une rencontre spatiale.");

        _memoryFragments.Add(FormattableString.Invariant(
            $"{SpatialHallSitePrefix(combat.RoomId, siteId)}start:{receipt.RequestId:N}:{receipt.ExpectedRunRevision}:{receipt.ExpectedMovementRevision}:{receipt.ExpectedGeometryRevision}:{receipt.CombatId.Value:N}"));
    }
}
