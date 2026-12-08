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
        "talent-interposition", "talent-designation", "talent-repli", "talents-first-row"];

    private static readonly EmotionalAffinityMatrixSnapshot TrainingAffinities = EmotionalAffinityMatrixSnapshot.Create(
        "developer-combat-training-neutral-v1",
        from attack in Enum.GetValues<EmotionalType>()
        from defense in Enum.GetValues<EmotionalType>()
        select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1.0));

    public static bool IsTraining(Run run) => run.Mode == RunMode.DeveloperCombatTraining;

    public static bool AcceptsScenario(string scenario) => Scenarios.Contains(scenario, StringComparer.Ordinal);

    public static bool IsPorteur(PlayerRunSnapshotCharacter character) =>
        character.DefinitionKey is "character.player.self" or "player.self";

    public static Run Create(Guid playerId, string accountName, PlayerRunSnapshotCharacter selected, string scenario,
        DateTimeOffset now)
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
        var porteurSkills = CreateTrainingSkills();
        var companionSkills = porteurSkills.Take(2).ToArray();
        var porteurSnapshot = CreateSnapshot(selected.CharacterId, selected.DefinitionKey, selected.DisplayName,
            100, 100, 12, 6, 24, porteurSkills);
        var companionSnapshot = CreateSnapshot(Guid.NewGuid(), "character.mina", "Mina", 85, 52,
            8, 3, 5, companionSkills);
        var run = Run.StartNew(playerId, SeedPrefix + scenario, Room.InfiniteWayLayout, "training-no-markov",
            room, now, maxHp: 100, currentHp: 100, attack: 12, defense: 6, speed: 24,
            playerSkills: porteurSnapshot.Skills.Select(skill => skill.ToRuntimeSkill()).ToArray(),
            mana: TrainingMana, maxMana: TrainingMana,
            emotionalAffinityMatrix: TrainingAffinities, mode: RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(playerId, accountName, [porteurSnapshot, companionSnapshot], now));
        run.SelectNode(node.Id.Value);

        var porteur = CreateAlly(porteurSnapshot, porteurSkills, "Protagonist");
        var companion = CreateAlly(companionSnapshot, companionSkills, "Support");
        var talents = scenario switch
        {
            "talent-interposition" => CounterGuardTalents.Interposition,
            "talent-designation" => CounterGuardTalents.Designation,
            "talent-repli" => CounterGuardTalents.Retreat,
            "talents-first-row" => CounterGuardTalents.Interposition | CounterGuardTalents.Designation | CounterGuardTalents.Retreat,
            _ => CounterGuardTalents.None,
        };
        var enemies = CreateEnemies(scenario)
            .Select((enemy, index) => (enemy, new SideBattlePosition(SideBattleRank.Front, index))).ToArray();
        var combat = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, node.Id,
            [(porteur, new SideBattlePosition(SideBattleRank.Front, 0)),
             (companion, new SideBattlePosition(scenario == "area" ? SideBattleRank.Front : SideBattleRank.Middle, 1))],
            enemies, now.UtcDateTime, canFlee: false, riskTier: RiskTier.Tendu, emotionalAffinityMatrix: TrainingAffinities, counterGuardTalents: talents);
        run.StartTacticalCombat(combat);

        return run;
    }

    private static CombatantSkill[] CreateTrainingSkills() =>
    [
        Attack("skill.basic.strike", "Coup de poing", "fist"),
        CombatantSkill.Create("skill.basic.guard", "Garde", "Guard", "Self", "Guard", 0, 0, 8,
            tags: ["visual:guard"], emotionalRegister: "Neutral"),
        Attack("skill.training.claw", "Griffe d’essai", "claw"),
        Attack("skill.training.sword", "Épée d’essai", "sword"),
        Attack("skill.training.dagger", "Dague d’essai", "dagger"),
        Attack("skill.training.spear", "Lance d’essai", "spear"),
        Attack("skill.training.greatsword", "Espadon d’essai", "greatsword"),
        Attack("skill.training.hammer", "Marteau d’essai", "hammer"),
        Attack("skill.training.bow", "Arc d’essai", "bow", ranged: true),
        Attack("skill.training.crossbow", "Arbalète d’essai", "crossbow", ranged: true),
        Attack("skill.training.staff", "Bâton d’essai", "staff", magic: true),
        Attack("skill.training.grimoire", "Grimoire d’essai", "grimoire", magic: true)
    ];

    private static Combatant[] CreateEnemies(string scenario) => scenario switch
    {
        "talent-interposition" or "talent-designation" or "talent-repli" or "talents-first-row" =>
        [
            Enemy("instructor", "Maître d’armes", 16,
                CombatantSkill.Create("skill.training.instructor", "Frappe d’essai", "Damage", "SingleEnemy", "Damage",
                    0, 0, basePower: 42, tags: ["melee", "visual:sword"], category: "Physical",
                    tacticalRange: 1, emotionalRegister: "Neutral"), vitality: 200),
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
        bool magic = false, TacticalAreaShape shape = TacticalAreaShape.Single) =>
        CombatantSkill.Create(key, name, "Damage", "SingleEnemy", "Damage", 0, 0, basePower: 7,
            tags: [ranged ? "ranged" : "melee", $"visual:{visual}"], category: magic ? "Magic" : "Physical",
            tacticalRange: ranged || magic ? 4 : 1, tacticalAreaShape: shape, emotionalRegister: "Neutral");

    private static RunCharacterSnapshot CreateSnapshot(Guid id, string key, string name, int maximum, int current,
        int attack, int defense, int speed, IReadOnlyCollection<CombatantSkill> skills)
    {
        var snapshot = RunCharacterSnapshot.Create(id, key, name,
            RunCharacterStatSnapshot.Create(maximum, attack, defense, 0, speed, 0, 0, TrainingMana, 0),
            skills.Select(skill => RunCharacterSkillSnapshot.Create(skill.Key, skill.DisplayName, skill.SkillType,
                skill.TargetingType, skill.EffectType, skill.ManaCost, skill.ChargeCost, skill.BasePower, skill.Category,
                tacticalRange: skill.TacticalRange, tacticalAreaShape: skill.TacticalAreaShape.ToString(),
                emotionalRegister: skill.EmotionalRegister, temporarySlot: "DeveloperSandbox")).ToArray(),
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
