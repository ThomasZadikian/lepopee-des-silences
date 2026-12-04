using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Combats.Tactical;

/// <summary>Déploie les combattants du catalogue sur les trois rangs du combat de profil.</summary>
public sealed class TacticalCombatFactory : ITacticalCombatFactory
{
    public const int MaxSideBattleEnemies = 3;

    public TacticalCombat CreateFromRoster(
        CombatId combatId,
        CombatRoster roster,
        Room room,
        NodeId nodeId,
        Run run,
        DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(room);

        var allies = roster.Allies.ToArray();
        var enemies = roster.Enemies.Take(MaxSideBattleEnemies).ToArray();
        var battlefield = TacticalBattlefield.ForSideBattle(Math.Max(allies.Length, enemies.Length));
        var allyCells = allies.Select((ally, index) => SideBattleRanks.Position(
            ally.Side, index == 0 ? SideBattleRank.Front : InitialRank(ally, SideBattleRank.Middle), index)).ToArray();
        var enemyCells = enemies.Select((enemy, index) => SideBattleRanks.Position(
            enemy.Side, InitialRank(enemy, SideBattleRank.Front), index)).ToArray();
        var equipment = allies.ToDictionary(
            ally => ally.Id.Value,
            ally => (IReadOnlyCollection<string>)(run.PlayerSnapshot?.Characters
                .FirstOrDefault(character => ally.CharacterInstanceId == character.CharacterId)
                ?.EquippedItemKeys
                .Concat(ally.EquipmentBehaviorCodes.Select(code => $"behavior:{code}"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray()
                ?? ally.EquipmentBehaviorCodes.Select(code => $"behavior:{code}").ToArray()));

        var selectedNode = room.GetNode(nodeId);
        // The player's chosen/generated tier lives directly on the node
        // (selectedNode.CombatRiskTier — set at generation and, for Combat/Rare nodes,
        // overridable via the "Difficulté" room selector / SetRoomRiskTierCommand). Elite
        // and RoomBoss/FinalBoss keep a fixed danger tier by design, mirroring
        // ResolveCurrentEventCommandHandler.GenerateEncounterDraft's catalogRiskLevel — but
        // Combat/Rare MUST reuse the node's own tier as-is. Reconstructing it from the
        // deployed enemy headcount (the previous approach) is lossy: Dangereux and Perilleux
        // can field the same number of opponents, so a "Périlleux" pick silently landed here as Dangereux —
        // understating AI aggression (TacticalEnemyAi) and the RiskTier-gated behaviors in
        // TacticalEnemyTurnDriver, on top of the identical bug fixed at draft-generation time.
        var riskTier = selectedNode.EventType switch
        {
            NodeEventType.RoomBoss or NodeEventType.FinalBoss => RiskTier.Fatal,
            NodeEventType.Elite => RiskTier.Dangereux,
            NodeEventType.Rare => (RiskTier)Math.Max(
                (int)RiskTier.Tendu, (int)(selectedNode.CombatRiskTier ?? RiskTier.Tendu)),
            _ => selectedNode.CombatRiskTier ?? RiskTier.Tendu
        };
        GridPosition? escapePosition = selectedNode.EventType == NodeEventType.Combat
            ? new GridPosition(0, 0)
            : null;

        return TacticalCombat.Create(
            combatId,
            run.Id,
            room.Id,
            nodeId,
            battlefield,
            [.. allies.Select((c, i) => (c, allyCells[i]))],
            [.. enemies.Select((c, i) => (c, enemyCells[i]))],
            createdAtUtc,
            roster.HitCounterDoubleDamageEnabled,
            roster.FirstHitCriticalEnabled,
            roster.LowHpDamageAmplificationEnabled,
            roster.DotDurationExtensionTicks,
            roster.DuelDamageAsymmetryEnabled,
            roster.DotMagnitudeBonus,
            roster.HealingBlocked,
            roster.PostDeathBasicAttackOnlyEnabled,
            roster.TapisPropreEnabled,
            roster.ThirdCupHealCorruptionEnabled,
            escapePosition,
            riskTier,
            equipment,
            roster.FalaiseWindEnabled,
            roster.PresentationsEnabled,
            roster.MiroirEnabled,
            roster.ForgottenSkillKey,
            run.EmotionalAffinityMatrix);
    }

    private static SideBattleRank InitialRank(Combatant actor, SideBattleRank defaultRank) =>
        actor.Archetype.ToLowerInvariant() switch
        {
            "support" or "fragile" or "caster" or "ranged" => SideBattleRank.Back,
            "guard" or "bruiser" or "tank" => SideBattleRank.Front,
            "skirmisher" or "rupture" or "assassin" => SideBattleRank.Middle,
            _ => defaultRank
        };
}
