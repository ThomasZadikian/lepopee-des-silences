using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

// Preview fixture only. The existing factory owns deployment, equipment and talent rules.
internal static class ClearingEncounter
{
    internal const string Key = "clearing";
    internal const string Wolf = "intro.wolf";
    internal const string HerbKey = "item.intro.medical-herb";
    internal const string InspectAction = "inspect";
    internal const int StartingWolfVitality = 60;
    internal static RunItem CreateHerb() => RunItem.Create(HerbKey,"Herbe médicinale",
        "Une herbe récoltée dans la clairière. Restaure 20 PV.",RunItemType.Consumable,RunItemRarity.Common,
        1,RunItemEffectType.Heal,20,isUsableInCombat:true,isUsableOutsideCombat:true);

    internal static string? RequiredAction(int round) => round switch
    {
        1 => Leds.GameEngine.Domain.Combats.Tactical.TacticalBasicAttack.Key,
        2 => Leds.GameEngine.Domain.Combats.Tactical.PorteurInnate.Key,
        3 => "item",
        4 => "move",
        5 => PorteurInnate.Key,
        _ => null
    };

    // The wounded wolf retreats on its regular activation after the hero's lesson.
    // All consequences (action cost, formation, turn advance, replay) are handled by the engine.
    internal static SideBattleRank? ScriptedEnemyMove(TacticalCombat combat, Combatant actor) =>
        combat.RoundNumber == 4 && actor.SourceKey == Wolf &&
        combat.Allies.Count == 1 && combat.RankOf(combat.Allies.Single()) == SideBattleRank.Back
            ? SideBattleRank.Back : null;

    internal static Run Start(string name, DateTimeOffset now, RunItem? pickedHerb=null)
    {
        var stats = PlayerCharacterStatBlock.CreateDefaultPorteur();
        var player = Guid.NewGuid();
        var member = RunCharacterSnapshot.Create(Guid.NewGuid(), "character.player.self", name,
            RunCharacterStatSnapshot.Create(stats.MaxVitality, stats.AttackPower, stats.Defense,
                stats.StartingGuard, stats.Speed, stats.Initiative, stats.Focus, stats.Mana, stats.Charge,
                stats.MagicAttack, stats.MagicDefense, stats.Movement), [], emotionalRegisterCode: "Neutral");
        var neutral = EmotionalAffinityMatrixSnapshot.Create("preview-clearing-neutral",
            from attack in Enum.GetValues<EmotionalType>()
            from defense in Enum.GetValues<EmotionalType>()
            select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1));
        // Internal encounter identifier for a disposable run, never an exploration route.
        var encounter = MapNode.Create(NodeEventType.Combat, 20, "training.no-loot", 0, 0, []);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", null, [encounter]);
        var run = Run.StartNew(player, Key, Room.InfiniteWayLayout, "intro", room, now,
            maxHp: stats.MaxVitality, currentHp: stats.MaxVitality, attack: stats.AttackPower,
            defense: stats.Defense, speed: stats.Speed, mana: stats.Mana, maxMana: stats.Mana,
            emotionalAffinityMatrix: neutral, mode: RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(player, name, [member], now));
        run.SelectNode(encounter.Id.Value);
        // The intro transfers the exact collected item; a direct debug duel starts with the same fixture.
        run.AddRunItem(pickedHerb??CreateHerb(),new RunItemOrigin(RunItemOriginKind.Exploration,"La Clairière"));
        var hero = Combatant.Create(CombatantId.New(), member.DefinitionKey, name, CombatantSide.Player,
            "Protagonist", stats.MaxVitality, stats.MaxVitality, stats.StartingGuard, stats.StartingGuard,
            stats.Mana, stats.Charge, attackPower: stats.AttackPower, defense: stats.Defense,
            speed: stats.Speed, focus: stats.Focus, maxMana: stats.Mana, magicAttack: stats.MagicAttack,
            magicDefense: stats.MagicDefense, movement: stats.Movement,
            characterInstanceId: member.CharacterId, sourceDefinitionKey: member.DefinitionKey);
        // Scripted introductory duel guarantees the first two lessons can land.
        hero.ApplyEquipmentCombatModifiers(100, 0, 0);
        var bite = CombatantSkill.Create("skill.wolf.bite", "Morsure", "Damage", "SingleEnemy", "Damage",
            0, 0, 10, tags: ["melee", "visual:claw"], category: "Physical", tacticalRange: 1,
            emotionalRegister: "Neutral");
        var wolf = Combatant.CreateEnemy(Wolf, "Loup blessé", "Guard", maxVitality: 100,
            skills: [bite], startingGuard:20, attackPower: 16, defense: 1, speed: 8, mana: 8,
            rarity:"Common",talentLoadout:new EnemyTalentLoadout(0,0,false,null,
                Leds.GameEngine.Domain.Combats.Tactical.SideBattleRank.Front,
                [new EnemyTalentEntry("Morsure","Inflige des dégâts physiques à un ennemi au corps à corps.","Innate")]));
        wolf.ApplyEquipmentCombatModifiers(100, 0, 0);
        // He is already injured before the encounter, leaving enough PV for both casts.
        wolf.ApplyVitalityDamage(wolf.MaxVitality - StartingWolfVitality);
        var roster = new CombatRoster([hero], [wolf],
            HitCounterDoubleDamageEnabled: false, FirstHitCriticalEnabled: false,
            LowHpDamageAmplificationEnabled: false, DotDurationExtensionTicks: 0,
            DuelDamageAsymmetryEnabled: false, DotMagnitudeBonus: 0, HealingBlocked: false,
            FalaiseWindEnabled: false, PostDeathBasicAttackOnlyEnabled: false, TapisPropreEnabled: false,
            ThirdCupHealCorruptionEnabled: false, PresentationsEnabled: false, MiroirEnabled: false,
            ForgottenSkillKey: null);
        run.StartTacticalCombat(new TacticalCombatFactory().CreateFromRoster(
            CombatId.New(), roster, room, encounter.Id, run, now.UtcDateTime));
        return run;
    }
}
