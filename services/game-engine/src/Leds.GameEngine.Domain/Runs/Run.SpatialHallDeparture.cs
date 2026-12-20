using System.Globalization;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs.Spatial
{
    public sealed record SpatialHallDepartureReceipt(
        Guid RequestId, CombatId DuelId, long ExpectedRunRevision, RoomId DestinationRoomId, long AppliedRunRevision);
}

namespace Leds.GameEngine.Domain.Runs
{
    public sealed partial class Run
    {
        private static string SpatialHallDeparturePrefix(RoomId source) =>
            $"{SpatialHallEncounterPrefix}{source.Value:N}:departure:";

        public SpatialHallDepartureReceipt? GetSpatialHallDepartureReceipt(RoomId source)
        {
            var prefix = SpatialHallDeparturePrefix(source);
            var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
            if (stored is null) return null;
            var fields = stored[prefix.Length..].Split(':');
            if (fields.Length != 5 || !Guid.TryParseExact(fields[0], "N", out var requestId) || requestId == Guid.Empty
                || !Guid.TryParseExact(fields[1], "N", out var duelId) || duelId == Guid.Empty
                || !long.TryParse(fields[2], NumberStyles.None, CultureInfo.InvariantCulture, out var expected)
                || !Guid.TryParseExact(fields[3], "N", out var destination) || destination == Guid.Empty
                || !long.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out var applied)
                || expected == long.MaxValue || applied != expected + 1)
                throw new InvalidOperationException("The saved spatial Hall departure receipt is invalid.");
            return new(requestId, new(duelId), expected, new(destination), applied);
        }

        public bool CanAcknowledgeSpatialHallDuel(NodeId site, CombatId duelId)
            => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal && Status == RunStatus.Active
                && HasHallExitGuard && CurrentRoom.State == RoomState.Active && !CurrentRoom.CurrentNodeId.HasValue
                && !HasPendingRewardOffer && GetSpatialHallGateStage() == SpatialHallGateStage.PassPresented
                && _activeTacticalCombat is { Status: CombatStatus.ScriptedDefeat } combat
                && ActiveCombatId == duelId && combat.Id == duelId && combat.RunId == Id
                && combat.RoomId == CurrentRoomId && combat.NodeId == site
                && combat.Enemies.Count == 1 && TacticalCombat.IsHallHimlit(combat.Enemies.Single())
                && GetSpatialHallEngagementReceipt(CurrentRoomId, site)?.CombatId == duelId
                && _memoryFragments.Contains(SpatialHallActiveReceipt(combat));

        /// <summary>Acknowledges the persisted spatial duel and enters the authored adjacent Palier.
        /// The application owns the canonical catalog and destination profile checks and atomic commit.</summary>
        public SpatialHallDepartureReceipt ConfirmSpatialHallDeparture(
            NodeId site, CombatId duelId, Guid requestId, long expectedRunRevision, Room nextRoom)
        {
            ArgumentNullException.ThrowIfNull(nextRoom);
            var source = CurrentRoomId;
            if (requestId == Guid.Empty || expectedRunRevision != Revision || !CanAcknowledgeSpatialHallDuel(site, duelId)
                || nextRoom.Depth != CurrentDepth + 1 || !nextRoom.IsPalier || nextRoom.State != RoomState.Active
                || nextRoom.CurrentNodeId.HasValue || _rooms.Any(room => room.Id == nextRoom.Id)
                || GetSpatialHallDepartureReceipt(source) is not null)
                throw new DomainException("Cette traversée du seuil du Hall n’est pas disponible.");

            var receipt = new SpatialHallDepartureReceipt(requestId, duelId, expectedRunRevision, nextRoom.Id,
                checked(Revision + 1));
            _memoryFragments.Remove(SpatialHallActiveReceipt(_activeTacticalCombat!));
            _memoryFragments.Add(SpatialHallSitePrefix(source, site) + SpatialHallScriptedDefeat);
            _memoryFragments.Add(FormattableString.Invariant(
                $"{SpatialHallDeparturePrefix(source)}{requestId:N}:{duelId.Value:N}:{expectedRunRevision}:{nextRoom.Id.Value:N}:{receipt.AppliedRunRevision}"));
            ClearActiveSpatialCombat();
            // The scripted crossing is neither a combat victory nor an empty-room drain.
            EnterConfirmedRoom(nextRoom, restoreVitality: true);
            return receipt;
        }
    }
}
