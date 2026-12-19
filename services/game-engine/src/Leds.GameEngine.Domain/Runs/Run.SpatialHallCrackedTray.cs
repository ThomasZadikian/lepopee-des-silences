using System.Globalization;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Runs;

public sealed record SpatialHallCrackedTrayReceipt(Guid RequestId, long ExpectedRunRevision, long ExpectedMovementRevision,
    int ExpectedGeometryRevision, string ChoiceId);

public sealed partial class Run
{
    private string SpatialHallCrackedTrayPrefix => $"{SpatialHallEncounterPrefix}{CurrentRoomId.Value:N}:cracked-tray:";

    public bool HasSpatialHallCrackedTray => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal
        && GeneratorVersion == Room.InfiniteWayLayout && CurrentRoomIndex == 0 && CurrentRoom.IsEntranceHall;

    public bool CanChooseSpatialHallCrackedTray => HasSpatialHallCrackedTray && Status == RunStatus.Active
        && CurrentRoom.State == RoomState.Active && !CurrentRoom.CurrentNodeId.HasValue
        && !HasActiveCombat && !HasPendingRewardOffer;

    public static bool IsSpatialHallCrackedTrayChoice(string? choiceId) => choiceId is "help" or "watch" or "report" or "pass";

    public SpatialHallCrackedTrayReceipt? GetSpatialHallCrackedTrayReceipt()
    {
        var prefix = SpatialHallCrackedTrayPrefix;
        var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        if (stored is null) return null;
        var fields = stored[prefix.Length..].Split(':');
        if (fields.Length != 5 || !Guid.TryParseExact(fields[0], "N", out var requestId) || requestId == Guid.Empty
            || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var runRevision)
            || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var movementRevision)
            || !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var geometryRevision)
            || geometryRevision < 1 || !IsSpatialHallCrackedTrayChoice(fields[4]))
            throw new InvalidOperationException("The saved spatial servant choice is invalid.");
        return new(requestId, runRevision, movementRevision, geometryRevision, fields[4]);
    }

    /// <summary>Records the authored choice once. The spatial authority owns location, proximity and request validation.</summary>
    public void RecordSpatialHallCrackedTrayChoice(SpatialHallCrackedTrayReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        if (!CanChooseSpatialHallCrackedTray || receipt.RequestId == Guid.Empty
            || receipt.ExpectedRunRevision != Revision || receipt.ExpectedMovementRevision < 0
            || receipt.ExpectedGeometryRevision < 1 || !IsSpatialHallCrackedTrayChoice(receipt.ChoiceId)
            || GetSpatialHallCrackedTrayReceipt() is not null)
            throw new DomainException("Le plateau fêlé n’est plus disponible.");

        var marker = receipt.ChoiceId switch
        {
            "help" => HallCrackedTrayEffects.Help,
            "watch" => HallCrackedTrayEffects.Watch,
            "report" => HallCrackedTrayEffects.Report,
            _ => null,
        };
        if (marker is not null && !_memoryFragments.Contains(marker, StringComparer.Ordinal))
            AddMemoryFragment(marker);
        _memoryFragments.Add(FormattableString.Invariant(
            $"{SpatialHallCrackedTrayPrefix}{receipt.RequestId:N}:{receipt.ExpectedRunRevision}:{receipt.ExpectedMovementRevision}:{receipt.ExpectedGeometryRevision}:{receipt.ChoiceId}"));
    }
}
