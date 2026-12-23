using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

// Preview fixture only. The existing factory owns deployment, equipment and talent rules.
internal static class ClearingEncounter
{
    internal const string Key = "clearing";
    internal const string Wolf = "intro.wolf";

    internal static Run Start(string name, DateTimeOffset now)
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
        var hero = Combatant.Create(CombatantId.New(), member.DefinitionKey, name, CombatantSide.Player,
            "Protagonist", stats.MaxVitality, stats.MaxVitality, stats.StartingGuard, stats.StartingGuard,
            stats.Mana, stats.Charge, attackPower: stats.AttackPower, defense: stats.Defense,
            speed: stats.Speed, focus: stats.Focus, maxMana: stats.Mana, magicAttack: stats.MagicAttack,
            magicDefense: stats.MagicDefense, movement: stats.Movement,
            characterInstanceId: member.CharacterId, sourceDefinitionKey: member.DefinitionKey);
        var bite = CombatantSkill.Create("skill.wolf.bite", "Morsure", "Damage", "SingleEnemy", "Damage",
            0, 0, 10, tags: ["melee", "visual:claw"], category: "Physical", tacticalRange: 1,
            emotionalRegister: "Neutral");
        var wolf = Combatant.CreateEnemy(Wolf, "Loup blessé", "Guard", maxVitality: 46,
            skills: [bite], attackPower: 9, defense: 1, speed: 16, mana: 8);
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
