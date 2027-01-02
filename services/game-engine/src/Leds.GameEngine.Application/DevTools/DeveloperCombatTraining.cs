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
    private const int ConfiguredTrainingMana = 85;
    public const string ConfigurationScenario = "configuration";
    private const string SeedPrefix = "developer-combat-training-v1:";
    private static readonly string[] Scenarios = ["melee", "ranged", "magic", "area",
        "talent-interposition", "talent-designation", "talent-repli",
        "talent-elan", "talent-riposte-differee", "talent-protection-arriere",
        "talent-bond", "talent-double-riposte", "talent-partage",
        "talent-hyper-attentif", "talent-garde-collective", "talent-garde-solidaire",
        "talent-bond-rang", "talent-rafale", "talent-dernier-rempart",
        "talent-frenesie-bond", "talent-frenesie-rafale", "talent-frenesie-rempart",
        "talent-serment-bond", "talent-serment-rafale", "talent-serment-rempart"];

    private const CounterGuardTalents LeapBranch = CounterGuardTalents.Interposition | CounterGuardTalents.Elan
        | CounterGuardTalents.LeapingStrike | CounterGuardTalents.VigilantLeap;
    private const CounterGuardTalents ReactionBranch = CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte
        | CounterGuardTalents.DoubleRiposte | CounterGuardTalents.CollectiveRearProtection;
    private const CounterGuardTalents DefenseBranch = CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection
        | CounterGuardTalents.SharedProtection | CounterGuardTalents.SteadfastGuard;

    private static readonly EmotionalAffinityMatrixSnapshot TrainingAffinities = ElementalCombatRules.Matrix;

    public static bool IsTraining(Run run) => run.Mode == RunMode.DeveloperCombatTraining;

    public static bool ContainsRetiredPalace(Run run)=>
        DeveloperHallTraining.SourceRunId(run)!=null ||
        run.ActiveCombatId!=null&&run.RequireActiveTacticalCombat().Enemies.Any(e=>
            e.SourceDefinitionKey.StartsWith("canon.enemy.",StringComparison.OrdinalIgnoreCase)||
            e.SourceDefinitionKey.ToLowerInvariant() is "boss.tome-ouvert" or "boss.final.himlit");

    public static bool AcceptsScenario(string scenario) => Scenarios.Contains(scenario, StringComparer.Ordinal)
        || scenario == DeveloperBossTraining.Scenario
        || DeveloperEnemyTalentTraining.Parse(scenario) is not null;

    public static string? ValidationError(DeveloperTrainingSetup setup,bool allowRetiredEnemies=false)
    {
        if (setup.Enemies is not { Count: >= 1 and <= 3 } enemies)
            return "Choisis entre un et trois ennemis.";
        if (setup.HeroTalent is { } talent &&
            (!talent.StartsWith("talent-", StringComparison.Ordinal) || !Scenarios.Contains(talent, StringComparer.Ordinal)))
            return "Les talents du Porteur sélectionnés sont inconnus.";

        if (setup.HeroicRank is { } rank && (rank is < 1 or > 10
            || setup.HeroTalent?.StartsWith("talent-serment-", StringComparison.Ordinal) != true))
            return "Les talents héroïques nécessitent une branche complète et Frénésie.";

        var bossFound = false;
        foreach (var enemy in enemies)
        {
            if (enemy is null || enemy.Level is < 1 or > 7 ||
                enemy.Rarity is not ("Common" or "Uncommon" or "Rare" or "Epic" or "Legendary" or Combatant.ChromaticRarity))
                return "Chaque ennemi doit avoir un niveau de 1 à 7 et une rareté valide.";

            if (enemy.Kind == "boss")
            {
                if (bossFound) return "Un seul boss est autorisé.";
                if (enemy.Branch is not null) return "Le Grand mannequin a sa propre branche.";
                bossFound = true;
            }
            else
            {
                if (enemy.Kind is not ("dummy" or "plateau" or "sentinel") || (!allowRetiredEnemies && enemy.Kind is ("plateau" or "sentinel")))
                    return "Choisis un ennemi disponible dans l’atelier.";
                if (enemy.Level == 1 && enemy.Branch is not null)
                    return "Un ennemi de niveau 1 ne possède que son inné.";
                if (enemy.Level > 1 && (enemy.Branch is not { } branch || !(enemy.Kind switch
                    {
                        "dummy" => DeveloperEnemyTalentTraining.IsBranch(branch),
                        "plateau" => DeveloperPlateauTraining.IsBranch(branch),
                        "sentinel" => DeveloperSentinelTraining.IsBranch(branch),
                        _ => false,
                    })))
                    return "Choisis une branche propre à cet ennemi.";
            }
        }
        return null;
    }

    internal static Combatant CreateConfiguredEnemy(DeveloperTrainingEnemy enemy, int index, int total)
    {
        if (enemy.Kind == "boss")
            return DeveloperBossTraining.CreateBoss(new(5, Math.Min(enemy.Level - 1, 5), enemy.Level == 7),
                enemy.Rarity);

        if (enemy.Kind == "plateau")
            return DeveloperPlateauTraining.Create(enemy.Level, enemy.Branch, enemy.Rarity);
        if (enemy.Kind == "sentinel")
            return DeveloperSentinelTraining.Create(enemy.Level, enemy.Branch, enemy.Rarity);

        var build = new DeveloperEnemyTalentTraining.Build(
            enemy.Level == 1 ? "dummy-1" : $"dummy-{enemy.Branch}-{enemy.Level}", enemy.Branch, enemy.Level, enemy.Rarity);
        return DeveloperEnemyTalentTraining.Create(build, total == 1 ? "Mannequin d’essai" : $"Mannequin d’essai {index + 1}");
    }

    public static bool IsPorteur(PlayerRunSnapshotCharacter character) =>
        character.DefinitionKey is "character.player.self" or "player.self";

    public static Run Create(Guid playerId, string accountName, PlayerRunSnapshotCharacter selected, string scenario,
        DateTimeOffset now, CombatTalentProgression? bossTalents = null, DeveloperTrainingSetup? setup = null,bool allowRetiredEnemies=false)
    {
        ArgumentNullException.ThrowIfNull(selected);
        if (setup is null)
        {
            if (!AcceptsScenario(scenario)) throw new ArgumentOutOfRangeException(nameof(scenario));
        }
        else
        {
            if (scenario != ConfigurationScenario) throw new ArgumentOutOfRangeException(nameof(scenario));
            if (ValidationError(setup,allowRetiredEnemies) is { } error) throw new ArgumentException(error, nameof(setup));
        }
        if (!IsPorteur(selected))
            throw new ArgumentException("Only a playable Porteur can enter the combat training.", nameof(selected));

        var node = MapNode.Create(NodeEventType.Combat, riskLevel: 20, rewardProfile: "training.no-loot",
            row: 0, lane: 0, parentNodeIds: []);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", bossProfile: null, nodes: [node]);
        room.AttachCatalogBinding(new CatalogRoomBinding("room.developer-island.training", "Île · Atelier de combat",
            "Affrontement d’essai, sans équipement ni récompense.", null, null, null, null, false));
        // The reaction presets deliberately let one use of Garde absorb the
        // instructor's whole hit so the zero-vitality-loss case is reproducible.
        var frenzyScenario = scenario is "talent-frenesie-bond" or "talent-frenesie-rafale" or "talent-frenesie-rempart";
        var bossScenario = scenario == DeveloperBossTraining.Scenario || setup?.Enemies?.Any(enemy => enemy?.Kind == "boss") == true;
        var reinforced = setup?.ReinforcedParty ?? bossScenario;
        var mana = setup is null ? TrainingMana : ConfiguredTrainingMana;
        var leapScenario = scenario is "talent-bond" or "talent-hyper-attentif";
        // The Rafale fixture shows the first +2% as a visible integer speed point.
        var dummy = DeveloperEnemyTalentTraining.Parse(scenario);
        var basicSkills = CreateBasicActions(reinforced ? 28 : frenzyScenario
            || scenario is "talent-riposte-differee" or "talent-double-riposte" or "talent-garde-collective" ? 20 : 8,
            calibration: setup is not null || dummy is not null || bossScenario);
        // Keep a player opening for the training menus even against the fastest
        // level-seven Mannequin. Its own initiative and effective speed still scale.
        var porteurSpeed = setup is not null ? 40
            : scenario is "talent-rafale" or "talent-frenesie-rafale" ? 50 : dummy is not null ? 30 : 24;
        var porteurSnapshot = CreateSnapshot(selected.CharacterId, selected.DefinitionKey, selected.DisplayName,
            reinforced ? 220 : 100, reinforced ? 220 : 100, reinforced ? 32 : 12, reinforced ? 19 : 6, porteurSpeed, basicSkills, mana);
        var companionSnapshot = CreateSnapshot(Guid.NewGuid(), "character.mina", "Mina", reinforced ? 185 : 85, reinforced ? 185 : setup is not null ? 85 : 52,
            reinforced ? 26 : 8, reinforced ? 15 : 3, 5, basicSkills, mana);
        var rearAlly = setup is not null || bossScenario || frenzyScenario || scenario is "talent-garde-solidaire" or "talent-dernier-rempart"
            ? CreateSnapshot(Guid.NewGuid(), "character.elise", "Élise", reinforced ? 170 : 85, reinforced ? 170 : 85,
                reinforced ? 24 : 8, reinforced ? 14 : 3, 6, basicSkills, mana) : null;
        var run = Run.StartNew(playerId, SeedPrefix + scenario, Room.InfiniteWayLayout, "training-no-markov",
            room, now, maxHp: porteurSnapshot.StatBlock.MaxVitality, currentHp: porteurSnapshot.CurrentVitality,
            attack: porteurSnapshot.StatBlock.AttackPower, defense: porteurSnapshot.StatBlock.Defense, speed: porteurSpeed,
            playerSkills: porteurSnapshot.Skills.Select(skill => skill.ToRuntimeSkill()).ToArray(),
            mana: mana, maxMana: mana,
            emotionalAffinityMatrix: TrainingAffinities, mode: RunMode.DeveloperCombatTraining);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(playerId, accountName,
            rearAlly is null ? [porteurSnapshot, companionSnapshot] : [porteurSnapshot, companionSnapshot, rearAlly], now));
        run.SelectNode(node.Id.Value);

        var porteur = CreateAlly(porteurSnapshot, basicSkills, "Protagonist");
        var companion = CreateAlly(companionSnapshot, basicSkills, "Support");
        var talentPreset = setup?.HeroTalent ?? scenario;
        var heroic = talentPreset.StartsWith("talent-serment-", StringComparison.Ordinal);
        if (heroic) talentPreset = talentPreset.Replace("talent-serment-", "talent-frenesie-", StringComparison.Ordinal);
        var talents = talentPreset switch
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
        if (heroic) talents |= TacticalCombat.HeroicUpgradesForRank(setup?.HeroicRank ?? 1);
        var enemyParty = setup?.Enemies is { } configured
            ? configured.Select((enemy, index) => CreateConfiguredEnemy(enemy!, index, configured.Count)).ToArray()
            : bossScenario
            ? [DeveloperBossTraining.CreateBoss(bossTalents), DeveloperBossTraining.CreateCompanion("I"), DeveloperBossTraining.CreateCompanion("II")]
            : dummy is null ? CreateEnemies(scenario, frenzyScenario) : [DeveloperEnemyTalentTraining.Create(dummy)];
        var enemies = enemyParty
            .Select((enemy, index) => (enemy, new SideBattlePosition(
                (setup is null && bossScenario && index == 0)
                || (setup is not null && TacticalCombat.HasTrainingBossTalent(enemy, 1)) || leapScenario || (scenario == "talent-bond-rang" && index < 2)
                    ? SideBattleRank.Back : enemy.EnemyTalents?.InitialRank ?? SideBattleRank.Front,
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
            allies, enemies, now.UtcDateTime, canFlee: false, riskTier: RiskTier.Unrated,
            emotionalAffinityMatrix: TrainingAffinities, counterGuardTalents: talents, talentTechniquesOnly: true);
        if (bossScenario) combat.InitializeTrainingBossAura();
        run.StartTacticalCombat(combat);

        return run;
    }

    public static TacticalCombatEventDto? Opening(TacticalCombat combat) => DeveloperBossTraining.Opening(combat);

    private static CombatantSkill[] CreateBasicActions(int guardPower, bool calibration)
    {
        var skills = new List<CombatantSkill>
        {
            Attack("skill.basic.strike", "Coup de poing", "fist", power: calibration ? 14 : 7),
            CombatantSkill.Create("skill.basic.guard", "Garde", "Guard", "Self", "Guard", 0, 0, guardPower,
                tags: ["visual:guard"], emotionalRegister: "Neutral"),
        };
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
        int attack, int defense, int speed, IReadOnlyCollection<CombatantSkill> skills, int mana)
    {
        var snapshot = RunCharacterSnapshot.Create(id, key, name,
            RunCharacterStatSnapshot.Create(maximum, attack, defense, 0, speed, 0, 0, mana, 0),
            skills.Select(skill => RunCharacterSkillSnapshot.Create(skill.Key, skill.DisplayName, skill.SkillType,
                skill.TargetingType, skill.EffectType, skill.ManaCost, skill.ChargeCost, skill.BasePower, skill.Category,
                basePowerIsPercentOfMaxVitality: skill.BasePowerIsPercentOfMaxVitality,
                tacticalRange: skill.TacticalRange, tacticalAreaShape: skill.TacticalAreaShape.ToString(),
                cooldown: skill.Cooldown, emotionalRegister: skill.EmotionalRegister, temporarySlot: "DeveloperSandbox")).ToArray(),
            emotionalRegisterCode: "Neutral");
        snapshot.UpdateCurrentResources(current, mana);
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
