using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>A disposable, development-only encounter. Nothing is published in the Catalog or granted to the Player profile.</summary>
public static class DeveloperCombatTraining
{
    private const int TrainingMana = 8;
    private const string SeedPrefix = "developer-combat-training-v1:";
    private static readonly string[] Scenarios = ["melee", "ranged", "magic", "area",
        "talent-interposition", "talent-designation", "talent-repli",
        "talent-elan", "talent-riposte-differee", "talent-protection-arriere",
        "talent-bond", "talent-double-riposte", "talent-partage",
        "talent-hyper-attentif", "talent-garde-collective", "talent-garde-solidaire",
        "talent-bond-rang", "talent-rafale", "talent-dernier-rempart",
        "talent-frenesie-bond", "talent-frenesie-rafale", "talent-frenesie-rempart"];

    private const CounterGuardTalents LeapBranch = CounterGuardTalents.Interposition | CounterGuardTalents.Elan
        | CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap;
    private const CounterGuardTalents ReactionBranch = CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte
        | CounterGuardTalents.DoubleRiposte | CounterGuardTalents.CollectiveRearProtection;
    private const CounterGuardTalents DefenseBranch = CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection
        | CounterGuardTalents.SharedProtection | CounterGuardTalents.SteadfastGuard;

    private static readonly EmotionalAffinityMatrixSnapshot TrainingAffinities = EmotionalAffinityMatrixSnapshot.Create(
        "developer-combat-training-neutral-v1",
        from attack in Enum.GetValues<EmotionalType>()
        from defense in Enum.GetValues<EmotionalType>()
        select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1.0));

    public static bool IsTraining(Run run) => run.Mode == RunMode.DeveloperCombatTraining;

    public static bool AcceptsScenario(string scenario) => Scenarios.Contains(scenario, StringComparer.Ordinal)
        || scenario == DeveloperBossTraining.Scenario
        || DeveloperEnemyTalentTraining.Parse(scenario) is not null;

    public static bool IsPorteur(PlayerRunSnapshotCharacter character) =>
        character.DefinitionKey is "character.player.self" or "player.self";

    public static Run Create(Guid playerId, string accountName, PlayerRunSnapshotCharacter selected, string scenario,
        DateTimeOffset now, CombatTalentProgression? bossTalents = null)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (!AcceptsScenario(scenario))
            throw new ArgumentOutOfRangeException(nameof(scenario));
        if (!IsPorteur(selected))
            throw new ArgumentException("Only a playable Porteur can enter the combat training.", nameof(selected));

        var node = MapNode.Create(NodeEventType.Combat, riskLevel: 20, rewardProfile: "training.no-loot",
            row: 0, lane: 0, parentNodeIds: [], combatRiskTier: RiskTier.Tendu);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", bossProfile: null, nodes: [node]);
        room.AttachCatalogBinding(new CatalogRoomBinding("room.developer-island.training", "Île · Atelier de combat",
            "Affrontement d’essai, sans équipement ni récompense.", null, null, null, null, false));
        // The reaction presets deliberately let one use of Garde absorb the
        // instructor's whole hit so the zero-vitality-loss case is reproducible.
        var frenzyScenario = scenario is "talent-frenesie-bond" or "talent-frenesie-rafale" or "talent-frenesie-rempart";
        var bossScenario = scenario == DeveloperBossTraining.Scenario;
        var leapScenario = scenario is "talent-bond" or "talent-hyper-attentif";
        // The Rafale fixture shows the first +2% as a visible integer speed point.
        var dummy = DeveloperEnemyTalentTraining.Parse(scenario);
        var basicSkills = CreateBasicSkills(bossScenario ? 28 : frenzyScenario
            || scenario is "talent-riposte-differee" or "talent-double-riposte" or "talent-garde-collective" ? 20 : 8,
            calibration: dummy is not null || bossScenario, bossScenario: bossScenario);
        // Keep a player opening for the training menus even against the fastest
        // level-seven Mannequin. Its own initiative and effective speed still scale.
        var porteurSpeed = scenario is "talent-rafale" or "talent-frenesie-rafale" ? 50 : dummy is not null ? 30 : 24;
        var porteurSnapshot = CreateSnapshot(selected.CharacterId, selected.DefinitionKey, selected.DisplayName,
            bossScenario ? 220 : 100, bossScenario ? 220 : 100, bossScenario ? 32 : 12, bossScenario ? 19 : 6, porteurSpeed, basicSkills);
        var companionSnapshot = CreateSnapshot(Guid.NewGuid(), "character.mina", "Mina", bossScenario ? 185 : 85, bossScenario ? 185 : 52,
            bossScenario ? 26 : 8, bossScenario ? 15 : 3, 5, basicSkills);
        var rearAlly = bossScenario || frenzyScenario || scenario is "talent-garde-solidaire" or "talent-dernier-rempart"
            ? CreateSnapshot(Guid.NewGuid(), "character.elise", "Élise", bossScenario ? 170 : 85, bossScenario ? 170 : 85,
                bossScenario ? 24 : 8, bossScenario ? 14 : 3, 6, basicSkills) : null;
        var run = Run.StartNew(playerId, SeedPrefix + scenario, Room.InfiniteWayLayout, "training-no-markov",
            room, now, maxHp: porteurSnapshot.StatBlock.MaxVitality, currentHp: porteurSnapshot.CurrentVitality,
            attack: porteurSnapshot.StatBlock.AttackPower, defense: porteurSnapshot.StatBlock.Defense, speed: porteurSpeed,
            playerSkills: porteurSnapshot.Skills.Select(skill => skill.ToRuntimeSkill()).ToArray(),
            mana: TrainingMana, maxMana: TrainingMana,
            emotionalAffinityMatrix: TrainingAffinities, mode: RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(playerId, accountName,
            rearAlly is null ? [porteurSnapshot, companionSnapshot] : [porteurSnapshot, companionSnapshot, rearAlly], now));
        run.SelectNode(node.Id.Value);

        var porteur = CreateAlly(porteurSnapshot, basicSkills, "Protagonist");
        var companion = CreateAlly(companionSnapshot, basicSkills, "Support");
        var talents = scenario switch
        {
            "talent-interposition" => CounterGuardTalents.Interposition,
            "talent-designation" => CounterGuardTalents.Designation,
            "talent-repli" => CounterGuardTalents.Retreat,
            "talent-elan" => CounterGuardTalents.Interposition | CounterGuardTalents.Elan,
            "talent-riposte-differee" => CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte,
            "talent-protection-arriere" => CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection,
            "talent-bond" => CounterGuardTalents.Interposition | CounterGuardTalents.Elan | CounterGuardTalents.LeapingStrike,
            "talent-double-riposte" => CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte,
            "talent-partage" => CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection | CounterGuardTalents.SharedProtection,
            "talent-hyper-attentif" => LeapBranch,
            "talent-garde-collective" => ReactionBranch,
            "talent-garde-solidaire" => DefenseBranch,
            "talent-bond-rang" => LeapBranch | CounterGuardTalents.RankWideLeap,
            "talent-rafale" => ReactionBranch | CounterGuardTalents.Flurry,
            "talent-dernier-rempart" => DefenseBranch | CounterGuardTalents.LastBastion,
            "talent-frenesie-bond" => LeapBranch | CounterGuardTalents.RankWideLeap | CounterGuardTalents.Frenzy,
            "talent-frenesie-rafale" => ReactionBranch | CounterGuardTalents.Flurry | CounterGuardTalents.Frenzy,
            "talent-frenesie-rempart" => DefenseBranch | CounterGuardTalents.LastBastion | CounterGuardTalents.Frenzy,
            _ => CounterGuardTalents.None,
        };
        var enemyParty = bossScenario
            ? [DeveloperBossTraining.CreateBoss(bossTalents), DeveloperBossTraining.CreateCompanion("I"), DeveloperBossTraining.CreateCompanion("II")]
            : dummy is null ? CreateEnemies(scenario, frenzyScenario) : [DeveloperEnemyTalentTraining.Create(dummy)];
        var enemies = enemyParty
            .Select((enemy, index) => (enemy, new SideBattlePosition(
                (bossScenario && index == 0) || leapScenario || (scenario == "talent-bond-rang" && index < 2) ? SideBattleRank.Back : SideBattleRank.Front,
                index))).ToArray();
        var allies = new List<(Combatant, SideBattlePosition)>
        {
            (porteur, new SideBattlePosition(scenario == "talent-bond-rang" ? SideBattleRank.Back
                : leapScenario ? SideBattleRank.Middle : SideBattleRank.Front, 0)),
            (companion, new SideBattlePosition(scenario == "area" || dummy is not null ? SideBattleRank.Front : SideBattleRank.Middle, 1))
        };
        if (rearAlly is not null)
            allies.Add((CreateAlly(rearAlly, basicSkills, "Support"), new SideBattlePosition(SideBattleRank.Back, 2)));
        var combat = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, node.Id,
            allies, enemies, now.UtcDateTime, canFlee: false, riskTier: RiskTier.Tendu,
            emotionalAffinityMatrix: TrainingAffinities, counterGuardTalents: talents);
        if (bossScenario) combat.InitializeTrainingBossAura();
        run.StartTacticalCombat(combat);

        return run;
    }

    public static TacticalCombatEventDto? Opening(TacticalCombat combat) => DeveloperBossTraining.Opening(combat);

    private static CombatantSkill[] CreateBasicSkills(int guardPower, bool calibration, bool bossScenario)
    {
        var skills = new List<CombatantSkill>
        {
            Attack("skill.basic.strike", "Coup de poing", "fist", power: calibration ? 14 : 7),
            CombatantSkill.Create("skill.basic.guard", "Garde", "Guard", "Self", "Guard", 0, 0, guardPower,
                tags: ["visual:guard"], emotionalRegister: "Neutral"),
        };
        if (calibration)
            skills.Add(CombatantSkill.Create(TacticalCombat.TrainingReferenceHeal, "Soin d’exercice",
                "Heal", "SingleAlly", "Heal", 0, 0, basePower: 20, basePowerIsPercentOfMaxVitality: true,
                cooldown: 1, category: "Magic", tags: ["visual:magic"], emotionalRegister: "Neutral"));
        if (bossScenario)
            skills.Add(CombatantSkill.Create(TacticalCombat.TrainingOpeningStrike, "Frappe d’ouverture",
                "Damage", "SingleEnemy", "Damage", 20, 0, basePower: 78, tacticalRange: 4,
                cooldown: 3, category: "Physical", tags: ["ranged", "visual:hammer"], emotionalRegister: "Neutral"));
        return skills.ToArray();
    }

    private static Combatant[] CreateEnemies(string scenario, bool frenzyScenario) => scenario switch
    {
        "talent-interposition" or "talent-designation" or "talent-repli"
            or "talent-elan" or "talent-protection-arriere" or "talent-partage" or "talent-bond" or "talent-hyper-attentif" or "talent-garde-solidaire" or "talent-dernier-rempart" =>
        [
            Enemy("instructor", "Maître d’armes", 16,
                CombatantSkill.Create("skill.training.instructor", "Frappe d’essai", "Damage", "SingleEnemy", "Damage",
                    0, 0, basePower: 42, tags: ["melee", "visual:sword"], category: "Physical",
                    tacticalRange: 1, emotionalRegister: "Neutral"), vitality: 200),
        ],
        "talent-riposte-differee" or "talent-garde-collective" =>
        [
            // Mina plays between the two enemies so the player can see the mark
            // and then test that the same round's second hit can trigger it.
            Enemy("archer", "Archer d’essai", 16,
                Attack("skill.training.bow", "Flèche", "bow", ranged: true), vitality: 200),
            Enemy("mage", "Mage d’essai", 3,
                Attack("skill.training.staff", "Onde magique", "staff", magic: true), vitality: 200),
        ],
        "talent-bond-rang" =>
        [
            Enemy("rank-1", "Cible de ligne A", 15, Attack("skill.training.rank-1", "Frappe d’essai", "sword"), vitality: 200),
            Enemy("rank-2", "Cible de ligne B", 14, Attack("skill.training.rank-2", "Frappe d’essai", "claw"), vitality: 200),
            Enemy("rank-3", "Cible d’avant", 13, Attack("skill.training.rank-3", "Frappe d’essai", "fist"), vitality: 200),
        ],
        _ when frenzyScenario || scenario is "talent-double-riposte" or "talent-rafale" =>
        [
            // Keep the intended ally wounded but alive after his second hit,
            // even after the Porteur has had a chance to counter the first one.
            Enemy("instructor", "Maître d’armes", 16,
                Attack("skill.training.instructor", "Frappe d’essai", "sword"), vitality: 320),
        ],
        "ranged" => [Enemy("archer", "Archer d’essai", 16,
            Attack("skill.training.bow", "Flèche", "bow", ranged: true))],
        "magic" => [Enemy("mage", "Mage d’essai", 16,
            Attack("skill.training.staff", "Onde magique", "staff", magic: true))],
        "area" => [Enemy("sweep", "Balayeur d’essai", 16,
            Attack("skill.training.sweep", "Balayage de rangée", "sword", shape: TacticalAreaShape.Cross))],
        _ => [
            Enemy("sword", "Bretteur d’essai", 16, Attack("skill.training.sword", "Coup d’épée", "sword")),
            Enemy("claw", "Griffe d’essai", 13, Attack("skill.training.claw", "Griffe", "claw")),
            Enemy("fist", "Pugiliste d’essai", 10, Attack("skill.training.fist", "Coup de poing", "fist"))
        ]
    };

    private static CombatantSkill Attack(string key, string name, string visual, bool ranged = false,
        bool magic = false, TacticalAreaShape shape = TacticalAreaShape.Single, int power = 7) =>
        CombatantSkill.Create(key, name, "Damage", "SingleEnemy", "Damage", 0, 0, basePower: power,
            tags: [ranged ? "ranged" : "melee", $"visual:{visual}"], category: magic ? "Magic" : "Physical",
            tacticalRange: ranged || magic ? 4 : 1, tacticalAreaShape: shape, emotionalRegister: "Neutral");

    private static RunCharacterSnapshot CreateSnapshot(Guid id, string key, string name, int maximum, int current,
        int attack, int defense, int speed, IReadOnlyCollection<CombatantSkill> skills)
    {
        var snapshot = RunCharacterSnapshot.Create(id, key, name,
            RunCharacterStatSnapshot.Create(maximum, attack, defense, 0, speed, 0, 0, TrainingMana, 0),
            skills.Select(skill => RunCharacterSkillSnapshot.Create(skill.Key, skill.DisplayName, skill.SkillType,
                skill.TargetingType, skill.EffectType, skill.ManaCost, skill.ChargeCost, skill.BasePower, skill.Category,
                basePowerIsPercentOfMaxVitality: skill.BasePowerIsPercentOfMaxVitality,
                tacticalRange: skill.TacticalRange, tacticalAreaShape: skill.TacticalAreaShape.ToString(),
                cooldown: skill.Cooldown, emotionalRegister: skill.EmotionalRegister, temporarySlot: "DeveloperSandbox")).ToArray(),
            emotionalRegisterCode: "Neutral");
        snapshot.UpdateCurrentResources(current, TrainingMana);
        return snapshot;
    }

    private static Combatant CreateAlly(RunCharacterSnapshot snapshot, IReadOnlyCollection<CombatantSkill> skills,
        string archetype) =>
        Combatant.Create(CombatantId.New(), snapshot.DefinitionKey, snapshot.DisplayName, CombatantSide.Player,
            archetype, snapshot.StatBlock.MaxVitality, snapshot.CurrentVitality, 0, 0, snapshot.CurrentMana, 0, skills,
            attackPower: snapshot.StatBlock.AttackPower, defense: snapshot.StatBlock.Defense, speed: snapshot.StatBlock.Speed,
            maxMana: snapshot.StatBlock.Mana, characterInstanceId: snapshot.CharacterId, sourceDefinitionKey: snapshot.DefinitionKey);

    private static Combatant Enemy(string identity, string name, int speed, CombatantSkill skill, int vitality = 30)
    {
        var enemy = Combatant.CreateEnemy($"developer.training.{identity}", name, "Guard", maxVitality: vitality,
            skills: [skill], attackPower: 4, defense: 1, speed: speed, magicAttack: 4, mana: TrainingMana);
        // Keep the first exchange reproducible for visual testing. This is a training-only stat bonus,
        // not an item or a change to the shared hit pipeline.
        enemy.ApplyEquipmentCombatModifiers(10, 0, 0);
        return enemy;
    }
}

public sealed record DeveloperCombatTrainingAccess(bool Enabled = false);
