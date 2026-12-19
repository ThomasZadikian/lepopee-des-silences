using System.Globalization;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs.Spatial
{
    public enum SpatialHallGateStage { Uncommitted, PassSigned, PassPresented }
    public enum SpatialHallGateAction { Sign, Present }
    public sealed record SpatialHallGateReceipt(Guid RequestId, long RunRevision, long MovementRevision, int GeometryRevision,
        SpatialHallGateAction Action);
}

namespace Leds.GameEngine.Domain.Runs
{
    public sealed partial class Run
    {
        private string SpatialHallGatePrefix => $"{SpatialHallEncounterPrefix}{CurrentRoomId.Value:N}:gate:";

        public bool CanActOnSpatialHallGate => ExplorationMode == ExplorationMode.Spatial && Status == RunStatus.Active
            && Mode == RunMode.Normal && CurrentRoom.IsEntranceHall && CurrentRoom.State == RoomState.Active
            && !CurrentRoom.CurrentNodeId.HasValue && !HasActiveCombat && !HasPendingRewardOffer;

        public SpatialHallGateStage GetSpatialHallGateStage() =>
            GetSpatialHallGateReceipt(SpatialHallGateAction.Present) is not null ? SpatialHallGateStage.PassPresented
                : GetSpatialHallGateReceipt(SpatialHallGateAction.Sign) is not null ? SpatialHallGateStage.PassSigned
                : SpatialHallGateStage.Uncommitted;

        public SpatialHallGateReceipt? GetSpatialHallGateReceipt(SpatialHallGateAction action)
        {
            var prefix = $"{SpatialHallGatePrefix}{action}:";
            var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
            if (stored is null) return null;
            var fields = stored[prefix.Length..].Split(':');
            if (fields.Length != 4 || !Guid.TryParseExact(fields[0], "N", out var id)
                || !long.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out var run)
                || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var movement)
                || !int.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out var geometry))
                throw new InvalidOperationException("The saved Hall gate receipt is invalid.");
            return new(id, run, movement, geometry, action);
        }

        /// <summary>Records only the administrative route. This does not resolve a
        /// graph exit, defeat Him’Lit, or make the transition to the Palier.</summary>
        public void RecordSpatialHallGateDecision(SpatialHallGateReceipt receipt)
        {
            ArgumentNullException.ThrowIfNull(receipt);
            var expected = receipt.Action switch
            {
                SpatialHallGateAction.Sign => SpatialHallGateStage.Uncommitted,
                SpatialHallGateAction.Present => SpatialHallGateStage.PassSigned,
                _ => throw new DomainException("Cette action ne correspond pas au poste du Hall."),
            };
            if (!CanActOnSpatialHallGate || GetSpatialHallGateStage() != expected || receipt.RequestId == Guid.Empty
                || receipt.RunRevision != Revision || receipt.MovementRevision < 0 || receipt.GeometryRevision < 1
                || Enum.GetValues<SpatialHallGateAction>().Any(action => GetSpatialHallGateReceipt(action)?.RequestId == receipt.RequestId))
                throw new DomainException("Ce choix n’est plus disponible au poste du Hall.");

            _memoryFragments.Add(FormattableString.Invariant(
                $"{SpatialHallGatePrefix}{receipt.Action}:{receipt.RequestId:N}:{receipt.RunRevision}:{receipt.MovementRevision}:{receipt.GeometryRevision}"));
        }
    }
}
