using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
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
        DateTime createdAtUtc) => CreateCore(combatId, roster, room, nodeId, run, createdAtUtc, authoredSpatialEvent: null);

    public TacticalCombat CreateSpatialOrdinary(CombatId combatId, CombatRoster roster, Room room,
        NodeId encounterId, Run run, DateTime createdAtUtc)
    {
        EnsureSpatialRoom(room, encounterId, run);
        return CreateCore(combatId, roster, room, encounterId, run, createdAtUtc, NodeEventType.Combat);
    }

    public TacticalCombat CreateSpatialHallHimlit(CombatId combatId, CombatRoster roster, Room room,
        NodeId encounterId, Run run, DateTime createdAtUtc)
    {
        EnsureSpatialRoom(room, encounterId, run);
        ArgumentNullException.ThrowIfNull(roster);
        if (!room.IsEntranceHall || roster.Enemies.Count != 1 || !TacticalCombat.IsHallHimlit(roster.Enemies.Single()))
            throw new DomainException("Le duel spatial exige Him’Lit seul à la porte du Hall.");
        return CreateCore(combatId, roster, room, encounterId, run, createdAtUtc, NodeEventType.RoomBoss);
    }

    private static void EnsureSpatialRoom(Room room, NodeId encounterId, Run run)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(run);
        if (run.ExplorationMode != ExplorationMode.Spatial || room.Id != run.CurrentRoomId
            || encounterId.Value == Guid.Empty)
            throw new DomainException("Le combat spatial doit appartenir à la pièce active.");
    }

    private static TacticalCombat CreateCore(CombatId combatId, CombatRoster roster, Room room, NodeId nodeId,
        Run run, DateTime createdAtUtc, NodeEventType? authoredSpatialEvent)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(room);

        var allies = roster.Allies.ToArray();
        var enemies = roster.Enemies.Take(MaxSideBattleEnemies).ToArray();
        // Keep all four actors available to the scripted opening, even after a hard approach.
        if (enemies.Any(TacticalCombat.IsHallHimlit))
            foreach (var ally in allies.Where(ally => ally.IsDefeated))
                ally.Revive(1);
        var allyPositions = allies.Select((ally, index) => new SideBattlePosition(
            InitialAllyRank(ally,index), index)).ToArray();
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

        foreach(var member in run.PlayerSnapshot?.Characters ?? [])
        {
            var current=HeroTalentTrees.CurrentSelection(member.DefinitionKey,member.TalentKeys);
            if(!member.TalentKeys.SequenceEqual(current))member.ReplaceTalentKeys(current);
        }
        var selectedByCharacter = (run.PlayerSnapshot?.Characters ?? [])
            .ToDictionary(member => member.CharacterId);
        var heroKits = new Dictionary<Guid, (IReadOnlyCollection<CombatantSkill> Skills, int Points)>();
        foreach (var ally in allies)
        {
            if (ally.CharacterInstanceId is not { } id || !selectedByCharacter.TryGetValue(id, out var member))
                continue;
            var kit = member.DefinitionKey.ToLowerInvariant() switch
            {
                "character.player.self" or "player.self" or "archetype.porteur" => PorteurFireTalents.Skills(member.TalentKeys),
                "character.thomas" => SatyrTalents.Skills(member.TalentKeys),
                "character.mina" => MinaCombatKit.Skills(member.TalentKeys),
                "character.mane" => ManeTalents.Skills(member.TalentKeys),
                _ => null
            };
            if (kit is not null)
                heroKits.Add(ally.Id.Value, (roster.CampaignBalance?kit.Select(CampaignCombatBalance.Skill).ToArray():kit, kit.Any(skill => skill.Key == PorteurInnate.Key) ? 0 : member.DefinitionKey == "character.thomas" ? SatyrTalents.Points(member.TalentKeys) : member.TalentKeys.Count));
        }
        var porteurTalents = HeroTalentTrees.CounterGuardFor(
            run.PlayerSnapshot?.Characters.FirstOrDefault()?.TalentKeys ?? []);

        var eventType = authoredSpatialEvent ?? CampaignCombatEvent.Normalize(room.GetNode(nodeId).EventType);
        var memory = run.MemoryFragments;
        var normalRun = run.Mode == RunMode.Normal;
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
            eventType == NodeEventType.Combat && (run.Mode != RunMode.DeveloperCombatTraining || roster.CampaignFleeAllowed),
            RiskTier.Unrated,
            equipment,
            roster.FalaiseWindEnabled,
            roster.PresentationsEnabled,
            roster.MiroirEnabled,
            roster.ForgottenSkillKey,
            run.EmotionalAffinityMatrix,
            counterGuardTalents: porteurTalents,
            heroKits: heroKits,
            talentTechniquesOnly: true,
            turnOrderReversed: roster.TurnOrderReversed,
            turnOrderLocked: roster.TurnOrderLocked,
            crackedTrayHelp: normalRun && memory.Contains(HallCrackedTrayEffects.Help),
            crackedTrayWatch: normalRun && memory.Contains(HallCrackedTrayEffects.Watch)
                && !memory.Contains(HallCrackedTrayEffects.WatchConsumed),
            crackedTrayReport: normalRun && memory.Contains(HallCrackedTrayEffects.Report)
                && !memory.Contains(HallCrackedTrayEffects.ReportConsumed), campaignBalance: roster.CampaignBalance);
    }

    // Campaign formation is keyed by identity, not roster order or archetype.
    // Unknown allies keep the generic role-based fallback; scripted encounters
    // that explicitly author positions are unaffected.
    private static SideBattleRank InitialAllyRank(Combatant actor,int index) =>
        actor.SourceDefinitionKey.ToLowerInvariant() switch
        {
            "character.player.self" or "player.self" or "archetype.porteur" => SideBattleRank.Front,
            "character.mina" or "character.thomas" => SideBattleRank.Middle,
            "character.mane" => SideBattleRank.Back,
            _ => index == 0 ? SideBattleRank.Front : InitialRank(actor,SideBattleRank.Middle)
        };

    private static SideBattleRank InitialRank(Combatant actor, SideBattleRank defaultRank) =>
        actor.Archetype.ToLowerInvariant() switch
        {
            "support" or "fragile" or "caster" or "ranged" => SideBattleRank.Back,
            "guard" or "bruiser" or "tank" => SideBattleRank.Front,
            "skirmisher" or "rupture" or "assassin" => SideBattleRank.Middle,
            _ => defaultRank
        };
}
