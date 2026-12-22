using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    // One run-local receipt per site; stored atomically with the combat/Run aggregate.
    // These are not lore rewards. Reserve the prefix against AddMemoryFragment.
    private const string SpatialHallEncounterPrefix = "spatial.hall.encounter.v1:";
    private const string SpatialHallScriptedDefeat = "scripted-defeat";

    public SpatialHallEncounterState GetSpatialHallEncounterState(RoomId roomId, NodeId engagementSiteId)
    {
        var prefix = SpatialHallSitePrefix(roomId, engagementSiteId);
        if (_memoryFragments.Contains(prefix + "won")) return SpatialHallEncounterState.Won;
        if (_memoryFragments.Contains(prefix + "fled")) return SpatialHallEncounterState.Fled;
        if (_memoryFragments.Contains(prefix + "defeated")) return SpatialHallEncounterState.Defeated;
        if (_memoryFragments.Contains(prefix + SpatialHallScriptedDefeat)) return SpatialHallEncounterState.ScriptedDefeat;
        return _memoryFragments.Any(fragment => fragment.StartsWith(prefix + "active:", StringComparison.Ordinal))
            ? SpatialHallEncounterState.Active
            : SpatialHallEncounterState.Available;
    }

    /// <summary>
    /// Attach an ordinary tactical encounter to a server-resolved spatial site, not a graph node.
    /// The caller authorizes the site and player proximity against live spatial state.
    /// </summary>
    public void StartSpatialHallCombat(TacticalCombat combat, NodeId engagementSiteId)
    {
        ArgumentNullException.ThrowIfNull(combat);
        EnsureSpatialHallCombatRoom();
        if (HasActiveCombat || HasPendingRewardOffer)
            throw new DomainException("La traversée n’est pas disponible pour une nouvelle rencontre.");
        // Tactical Combat.NodeId is the existing persistence slot for the stable engagement ID.
        // Never allow an actual graph node (including an exit) to double as that ID.
        if (engagementSiteId.Value == Guid.Empty || combat.RunId != Id || combat.RoomId != CurrentRoomId
            || combat.NodeId != engagementSiteId || CurrentRoom.Nodes.Any(node => node.Id == engagementSiteId)
            || combat.Enemies.Any(TacticalCombat.IsHallHimlit))
            throw new DomainException("Le combat ne correspond pas à une rencontre spatiale ordinaire du Hall.");
        if (GetSpatialHallEncounterState(CurrentRoomId, engagementSiteId) != SpatialHallEncounterState.Available)
            throw new DomainException("Cette rencontre du Hall a déjà été engagée.");

        AttachTacticalCombat(combat);
        _memoryFragments.Add(SpatialHallActiveReceipt(combat));
    }

    private void EnsureSpatialHallCombatRoom()
    {
        if (ExplorationMode != ExplorationMode.Spatial || Mode != RunMode.Normal || Status != RunStatus.Active
            || !(CurrentRoom.IsEntranceHall || CurrentRoom.IsPalier) || CurrentRoom.State != RoomState.Active || CurrentRoom.CurrentNodeId.HasValue)
            throw new DomainException("Un combat spatial exige une traversée active du Hall hors du graphe.");
    }

    private void SettleSpatialHallEncounter(string outcome)
    {
        EnsureSpatialHallCombatRoom();
        if (_activeTacticalCombat is not { } combat || ActiveCombatId != combat.Id
            || combat.RunId != Id || combat.RoomId != CurrentRoomId || combat.Enemies.Any(TacticalCombat.IsHallHimlit)
            || !_memoryFragments.Remove(SpatialHallActiveReceipt(combat)))
            throw new DomainException("Le combat actif n’est pas lié à cette rencontre spatiale.");
        _memoryFragments.Add(SpatialHallSitePrefix(combat.RoomId, combat.NodeId) + outcome);
    }

    private void ClearActiveSpatialCombat()
    {
        ActiveCombatId = null;
        _activeTacticalCombat = null;
        PlayerState.ClearGuard();
    }

    private static string SpatialHallSitePrefix(RoomId roomId, NodeId siteId)
        => $"{SpatialHallEncounterPrefix}{roomId.Value:N}:{siteId.Value:N}:";

    private static string SpatialHallActiveReceipt(TacticalCombat combat)
        => $"{SpatialHallSitePrefix(combat.RoomId, combat.NodeId)}active:{combat.Id.Value:N}";
}
