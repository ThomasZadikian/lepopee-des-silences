using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;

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
        var allyPositions = allies.Select((ally, index) => new SideBattlePosition(
            index == 0 ? SideBattleRank.Front : InitialRank(ally, SideBattleRank.Middle), index)).ToArray();
        var enemyPositions = enemies.Select((enemy, index) => new SideBattlePosition(
            enemy.EnemyTalents?.InitialRank ?? InitialRank(enemy, SideBattleRank.Front), index)).ToArray();
        var equipment = allies.ToDictionary(
            ally => ally.Id.Value,
            ally => (IReadOnlyCollection<string>)(run.PlayerSnapshot?.Characters
                .FirstOrDefault(character => ally.CharacterInstanceId == character.CharacterId)
                ?.EquippedItemKeys
                .Concat(ally.EquipmentBehaviorCodes.Select(code => $"behavior:{code}"))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray()
                ?? ally.EquipmentBehaviorCodes.Select(code => $"behavior:{code}").ToArray()));

        var selectedByCharacter = (run.PlayerSnapshot?.Characters ?? [])
            .ToDictionary(member => member.CharacterId);
        var heroKits = new Dictionary<Guid, (IReadOnlyCollection<CombatantSkill> Skills, int Points)>();
        foreach (var ally in allies)
        {
            if (ally.CharacterInstanceId is not { } id || !selectedByCharacter.TryGetValue(id, out var member))
                continue;
            var kit = member.DefinitionKey.ToLowerInvariant() switch
            {
                "character.thomas" => ThomasTalents.Skills(member.TalentKeys),
                "character.mina" => MinaCombatKit.Skills(member.TalentKeys),
                "character.mane" => ManeTalents.Skills(member.TalentKeys),
                _ => null
            };
            if (kit is not null)
                heroKits.Add(ally.Id.Value, (kit, member.TalentKeys.Count));
        }
        var porteurTalents = HeroTalentTrees.CounterGuardFor(
            run.PlayerSnapshot?.Characters.FirstOrDefault()?.TalentKeys ?? []);

        var selectedNode = room.GetNode(nodeId);
        // Normal traversals do not derive an AI setting from their node.
        var eventType = run.Mode == RunMode.Normal
            ? CampaignCombatEvent.Normalize(selectedNode.EventType) : selectedNode.EventType;
        var riskTier = run.Mode == RunMode.Normal ? RiskTier.Unrated : eventType switch
        {
            NodeEventType.RoomBoss or NodeEventType.FinalBoss => RiskTier.Fatal,
            NodeEventType.Elite => RiskTier.Dangereux,
            NodeEventType.Rare => (RiskTier)Math.Max(
                (int)RiskTier.Tendu, (int)(selectedNode.CombatRiskTier ?? RiskTier.Tendu)),
            _ => selectedNode.CombatRiskTier ?? RiskTier.Tendu
        };
        return TacticalCombat.Create(
            combatId,
            run.Id,
            room.Id,
            nodeId,
            [.. allies.Select((c, i) => (c, allyPositions[i]))],
            [.. enemies.Select((c, i) => (c, enemyPositions[i]))],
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
            eventType == NodeEventType.Combat && run.Mode != RunMode.DeveloperCombatTraining,
            riskTier,
            equipment,
            roster.FalaiseWindEnabled,
            roster.PresentationsEnabled,
            roster.MiroirEnabled,
            roster.ForgottenSkillKey,
            run.EmotionalAffinityMatrix,
            Events.HallAllySupport.Granted(run),
            counterGuardTalents: porteurTalents,
            heroKits: heroKits,
            talentTechniquesOnly: true,
            turnOrderReversed: roster.TurnOrderReversed,
            turnOrderLocked: roster.TurnOrderLocked);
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
