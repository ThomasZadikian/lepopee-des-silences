using System.Globalization;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Runs;

public sealed record SpatialHallRestReceipt(Guid RequestId, long RunRevision, long MovementRevision, int GeometryRevision);

public sealed partial class Run
{
    private string SpatialHallRestPrefix => $"{SpatialHallEncounterPrefix}{CurrentRoomId.Value:N}:campfire:";

    public bool CanUseSpatialHallRest => ExplorationMode == ExplorationMode.Spatial && Status == RunStatus.Active
        && Mode == RunMode.Normal && CurrentRoom.IsEntranceHall && CurrentRoom.State == RoomState.Active
        && !CurrentRoom.CurrentNodeId.HasValue && !HasActiveCombat && !HasPendingRewardOffer && !CurrentRoom.HallExitRestUsed;

    public SpatialHallRestReceipt? GetSpatialHallRestReceipt()
    {
        var prefix = SpatialHallRestPrefix;
        var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        if (stored is null) return null;
        var fields = stored[prefix.Length..].Split(':');
        if (fields.Length != 4 || !Guid.TryParseExact(fields[0], "N", out var id)
            || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var run)
            || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var movement)
            || !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var geometry))
            throw new InvalidOperationException("The saved Hall campfire receipt is invalid.");
        return new(id, run, movement, geometry);
    }

    /// <summary>Uses the same authored recovery and once-per-room charge as the exit campfire.</summary>
    public void UseSpatialHallRest(SpatialHallRestReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanUseSpatialHallRest || receipt.RequestId == Guid.Empty || receipt.RunRevision != Revision
            || receipt.MovementRevision < 0 || receipt.GeometryRevision < 1 || GetSpatialHallRestReceipt() is not null)
            throw new DomainException("Le feu du Hall n’est pas disponible.");
        CurrentRoom.RecordHallExitRest();
        RecoverFromRest();
        _memoryFragments.Add(FormattableString.Invariant(
            $"{SpatialHallRestPrefix}{receipt.RequestId:N}:{receipt.RunRevision}:{receipt.MovementRevision}:{receipt.GeometryRevision}"));
    }
}
