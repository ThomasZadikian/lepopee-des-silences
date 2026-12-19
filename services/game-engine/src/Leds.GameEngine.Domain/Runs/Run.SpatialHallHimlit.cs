using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    /// <summary>The spatial authority resolves and checks proximity to the door before calling this rule.</summary>
    public void EnsureCanStartSpatialHallHimlit(NodeId doorSite)
    {
        EnsureSpatialHallCombatRoom();
        if (!HasHallExitGuard || GetSpatialHallGateStage() != SpatialHallGateStage.PassPresented
            || HasActiveCombat || HasPendingRewardOffer || doorSite.Value == Guid.Empty
            || CurrentRoom.Nodes.Any(node => node.Id == doorSite)
            || GetSpatialHallEncounterState(CurrentRoomId, doorSite) != SpatialHallEncounterState.Available)
            throw new DomainException("La confrontation à la porte du Hall n’est pas disponible.");
    }

    /// <summary>Attaches the real duel to its spatial door, without touching the map graph.
    /// After ScriptedDefeat it remains attached for the explicit outro acknowledgement.</summary>
    public void StartSpatialHallHimlit(TacticalCombat combat, NodeId doorSite)
    {
        ArgumentNullException.ThrowIfNull(combat);
        EnsureCanStartSpatialHallHimlit(doorSite);
        if (combat.RunId != Id || combat.RoomId != CurrentRoomId || combat.NodeId != doorSite
            || combat.FleePermitted || combat.Enemies.Count != 1 || !TacticalCombat.IsHallHimlit(combat.Enemies.Single()))
            throw new DomainException("Le combat ne correspond pas au duel spatial de Him’Lit.");

        AttachTacticalCombat(combat);
        _memoryFragments.Add(SpatialHallActiveReceipt(combat));
    }
}
