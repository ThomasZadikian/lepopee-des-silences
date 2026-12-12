using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>Starts a disposable Island battle from the current state of a real Hall party.</summary>
public static class DeveloperHallTraining
{
    // A training seed already identifies the exercise. Keep the return route with
    // that identity so page refreshes do not need a browser-only breadcrumb.
    private const string SeedPrefix = "developer-hall-training-v1:";

    public static Guid? SourceRunId(Run run) =>
        run.Mode == RunMode.DeveloperCombatTraining
        && run.Seed.StartsWith(SeedPrefix, StringComparison.Ordinal)
        && Guid.TryParseExact(run.Seed.AsSpan(SeedPrefix.Length), "N", out var sourceId)
            ? sourceId : null;

    public static bool CanEnter(Run source, Guid characterId) => source.Mode == RunMode.Normal
        && source.IsAtSafePoint && source.CurrentRoom.IsEntranceHall && !source.PlayerState.IsDefeated
        && source.PlayerSnapshot?.Characters.FirstOrDefault()?.CharacterId == characterId;

    public static async Task<(Run Run, TacticalCombat Combat, IReadOnlyList<TacticalCombatEventDto> Opening)>
        CreateAsync(Run source, DeveloperTrainingSetup setup, ICombatFactory combatFactory,
            ICatalogContentGateway catalog, ITacticalCombatFactory tacticalFactory, ITacticalEnemyTurnDriver enemyTurns,
            DateTimeOffset now, CancellationToken ct)
    {
        var party = source.PlayerSnapshot ?? throw new ArgumentException("Source party is missing.", nameof(source));
        if (!CanEnter(source, party.Characters.First().CharacterId))
            throw new ArgumentException("The source run must be exploring the Hall.", nameof(source));
        if (setup.HeroTalent is not null || setup.HeroicRank is not null || setup.ReinforcedParty)
            throw new ArgumentException("A Hall exercise uses the current party.", nameof(setup));
        if (DeveloperCombatTraining.ValidationError(setup) is { } error)
            throw new ArgumentException(error, nameof(setup));

        var node = MapNode.Create(NodeEventType.Combat, riskLevel: 20, rewardProfile: "training.no-loot",
            row: 0, lane: 0, parentNodeIds: [], combatRiskTier: RiskTier.Tendu);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", bossProfile: null, nodes: [node]);
        room.AttachCatalogBinding(new CatalogRoomBinding("room.developer-island.training", "Île · Atelier de combat",
            "Essai isolé avec l’équipe du Hall.", null, null, null, null, false));
        var player = source.PlayerState;
        var run = Run.StartNew(source.PlayerId, SeedPrefix + source.Id.Value.ToString("N"),
            Room.InfiniteWayLayout, "training-no-markov", room, now,
            maxHp: player.MaxVitality, currentHp: player.CurrentVitality,
            attack: source.Attack, defense: source.Defense, speed: source.Speed,
            playerSkills: player.Skills.ToArray(), focus: source.Focus, mana: player.Mana,
            maxMana: player.MaxMana, charge: player.Charge,
            typedDamageReductions: source.TypedDamageReductions.ToDictionary(pair => pair.Key, pair => pair.Value),
            hitChanceBonusPercent: source.HitChanceBonusPercent,
            dotDurationReductionPercent: source.DotDurationReductionPercent,
            dotDamageReductionPercent: source.DotDamageReductionPercent,
            dotDamageBonusPercent: source.DotDamageBonusPercent,
            magicDamageBonusPercent: source.MagicDamageBonusPercent,
            magicDamageReductionPercent: source.MagicDamageReductionPercent,
            criticalChanceBonusPercent: source.CriticalChanceBonusPercent, guardBonusPercent: source.GuardBonusPercent,
            himLitProtectionEnabled: source.HimLitProtectionEnabled, healingBonusPercent: source.HealingBonusPercent,
            magicAttack: source.MagicAttack, magicDefense: source.MagicDefense,
            emotionalAffinityMatrix: source.EmotionalAffinityMatrix, mode: RunMode.DeveloperCombatTraining);
        if (player.Guard > 0) run.PlayerState.GainGuard(player.Guard);

        var equipped = party.Characters.SelectMany(member => member.EquipmentLoadout)
            .Select(item => item.RunItemId).ToHashSet();
        var equipmentCopies = source.OwnedRunItems.Where(item => equipped.Contains(item.Id.Value) && item.IsPalaceWardrobeEquipment)
            .ToDictionary(item => item.Id.Value, item => item.CopyForNextTraversal());
        foreach (var item in equipmentCopies.Values) run.AddRunItem(item);

        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, party.DisplayName,
            party.Characters.Select(member => CopyMember(member, equipmentCopies)).ToArray(), now));
        run.SelectNode(node.Id.Value);

        var combatId = CombatId.New();
        var configured = setup.Enemies!;
        var enemies = configured.Select((enemy, index) => DeveloperCombatTraining.CreateConfiguredEnemy(
            enemy!, index, configured.Count)).ToArray();
        var draft = new CombatEncounterDraft(run.Id.Value, room.Id.Value, node.Id.Value, room.RoomType.ToString(),
            room.Depth, node.RiskLevel, nameof(NodeEventType.Combat), [], RunBattlePreparation.BuildPartyAllies(run))
        {
            TrainingEnemies = enemies,
        };
        var (roster, _) = await RunBattlePreparation.BuildRosterAsync(combatFactory, catalog, combatId, run, room, draft, ct);
        var combat = tacticalFactory.CreateFromRoster(combatId, roster,
            room, node.Id, run, now.UtcDateTime);
        if (combat.TrainingBoss is { } boss && TacticalCombat.HasTrainingBossTalent(boss, 1))
            combat.MoveTrainingBoss(SideBattleRank.Back);
        combat.InitializeTrainingBossAura();
        run.StartTacticalCombat(combat);

        var entrance = DeveloperCombatTraining.Opening(combat);
        var ticks = TacticalImpactRecorder.BuildTickEvents(combat);
        var turns = enemyTurns.PlayWhileEnemyHasInitiative(combat);
        if (combat.Protagonist is { } protagonist) run.SyncProtagonistCombatResources(protagonist);
        var opening = entrance is null ? ticks.Concat(turns.Events) : ticks.Prepend(entrance).Concat(turns.Events);
        var events = opening.ToArray();
        CombatDamageRecorder.Record(combat, events, now.UtcDateTime);
        return (run, combat, events);
    }

    private static RunCharacterSnapshot CopyMember(RunCharacterSnapshot member, IReadOnlyDictionary<Guid, RunItem> gear)
    {
        var s = member.StatBlock;
        var copied = RunCharacterSnapshot.Create(member.CharacterId, member.DefinitionKey, member.DisplayName,
            RunCharacterStatSnapshot.Create(s.MaxVitality, s.AttackPower, s.Defense, s.StartingGuard, s.Speed,
                s.Initiative, s.Focus, s.Mana, s.Charge, s.MagicAttack, s.MagicDefense, s.Movement),
            member.Skills.Select(skill => RunCharacterSkillSnapshot.Create(skill.SkillDefinitionKey,
                skill.DisplayName, skill.SkillType, skill.TargetingMode, skill.EffectType, skill.ManaCost,
                skill.ChargeCost, skill.BasePower, skill.Category, skill.BasePowerIsPercentOfMaxVitality,
                skill.TacticalRange, skill.TacticalAreaShape, skill.RequiresLineOfSight, skill.Cooldown,
                skill.IsUltimate, skill.EmotionalRegister, skill.TemporarySlot)).ToArray(),
            member.EquippedItemKeys, member.EmotionalRegisterCode,
            member.EquipmentLoadout.Where(item => gear.ContainsKey(item.RunItemId)).Select(item => item with
            {
                RunItemId = gear[item.RunItemId].Id.Value,
                SourceOwnedItemInstanceId = null,
            }).ToArray());
        copied.UpdateCurrentResources(member.CurrentVitality, member.CurrentMana);
        copied.SetEquipmentEvasion(member.EquipmentEvasion);
        copied.ReplaceTalentKeys(member.TalentKeys);
        if (member.EquipmentBaseline is { } baseline)
            copied.SetEquipmentBaseline(baseline with { ProfileEquipment = [] });
        return copied;
    }
}
