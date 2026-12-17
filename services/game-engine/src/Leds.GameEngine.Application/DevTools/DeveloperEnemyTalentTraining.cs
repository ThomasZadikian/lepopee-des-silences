using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>Versioned, disposable build for the Mannequin. Does not publish encounter content.</summary>
internal static class DeveloperEnemyTalentTraining
{
    private const string DefinitionKey = "developer.enemy.training-dummy";
    private const string SourcePrefix = DefinitionKey + ".talents-v2.";
    private const string SkillPrefix = "skill.training.dummy.";
    private const int MaxRank = 5;
    private const int ReferenceVitality = 65;
    private const int ReferenceStrikePower = 16;
    private const int ReinforcedStrikePower = ReferenceStrikePower + 3;
    private const int SweepPower = ReferenceStrikePower + 4;
    private const int ReinforcedSweepPower = SweepPower + 3;
    private const int CreakPower = ReferenceStrikePower + 2;
    private const int ReinforcedCreakPower = CreakPower + 3;
    private const int EffroiFinalPower = ReferenceStrikePower + 10;
    private const int RuptureFinalPower = ReferenceStrikePower + 14;
    private static readonly EnemyTalentDto Innate = new("Frappe de bois", $"Frappe physique monocible au corps à corps. Puissance : {ReferenceStrikePower}.", "Innate");
    private static readonly IReadOnlyDictionary<string, (string Name, EnemyTalentDto[] Talents)> Branches =
        new Dictionary<string, (string, EnemyTalentDto[])>(StringComparer.Ordinal)
        {
            ["effroi"] = ("Effroi", [
                Node("Grincement", "Grincement inflige des dégâts magiques et réduit l’Attaque de la cible de 2 points pendant 2 tours."),
                Node("Hésitation", "Grincement réduit aussi la Vitesse de 2 points pendant 2 tours. Le Mannequin privilégie une cible qui n’a pas déjà tous ses malus."),
                Node("Crispation", "Grincement enlève 4 points d’Attaque au lieu de 2."),
                Node("Résonance", $"La puissance de base de Grincement passe de {CreakPower} à {ReinforcedCreakPower}."),
                Node("Écho de rang", "Grincement atteint tout le rang ciblé."),
            ]),
            ["rupture"] = ("Rupture", [
                Node("Traverse solide", $"La puissance de base de Frappe de bois passe de {ReferenceStrikePower} à {ReinforcedStrikePower}."),
                Node("Balayage", "Balayage inflige des dégâts physiques sur le rang ciblé. Le Mannequin privilégie le rang le plus peuplé."),
                Node("Fêlure", "Balayage réduit la Défense des cibles touchées de 2 points pendant 2 tours."),
                Node("Élan du ressort", $"La puissance de base de Balayage passe de {SweepPower} à {ReinforcedSweepPower}."),
                Node("Brèche", "Balayage enlève 4 points de Défense au lieu de 2."),
            ]),
            ["deni"] = ("Déni", [
                Node("Arc-bouté", "Arc-bouté confère 6 garde au Mannequin. Recharge : 2 tours."),
                Node("Contrefort", "Arc-bouté accorde 10 points de garde au lieu de 6."),
                Node("Renfort", "Arc-bouté donne aussi +2 points de Défense pendant 2 tours."),
                Node("Planches doublées", "Arc-bouté ajoute 4 points de Défense au lieu de 2."),
                Node("Ressort court", "La recharge d’Arc-bouté passe de 2 tours à 1."),
            ]),
        };

    internal sealed record Build(string Scenario, string? Branch, int Level, string Rarity = "Common")
    {
        public int Rank => Math.Clamp(Level - 1, 0, MaxRank);
        public bool Final => Level == 7;
        public CombatTalentProgression Progression => new(MaxRank, Rank, Final);
    }

    private static EnemyTalentDto Node(string name, string detail) => new(name, detail, "Branch");

    internal static bool IsBranch(string branch) => Branches.ContainsKey(branch);

    public static Build? Parse(string scenario)
    {
        if (scenario == "dummy-epic-deni-7") return new Build(scenario, "deni", 7, "Epic");
        if (scenario == "dummy-1") return new Build(scenario, null, 1);
        var parts = scenario.Split('-', 3);
        if (parts.Length != 3 || parts[0] != "dummy" || !Branches.ContainsKey(parts[1])
            || parts[2].Length != 1 || parts[2][0] is < '2' or > '7') return null;
        return new Build(scenario, parts[1], parts[2][0] - '0');
    }

    private static EnemyTalentDto FinalTalent(string branch) => new("Sursaut mécanique", branch switch
    {
        "effroi" => "Inflige des dégâts magiques sur le rang ciblé et les rangs adjacents. −3 points de Vitesse pendant 2 tours. Recharge : 3 tours.",
        "rupture" => "Inflige des dégâts physiques à tout le rang ciblé. Puissance : 30. Recharge : 3 tours.",
        _ => "Confère 18 garde et +4 points de Défense pendant 2 tours. Recharge : 3 tours.",
    }, "Final");

    public static EnemyTalentTreeDto? Describe(Combatant enemy)
    {
        if (enemy.Side != CombatantSide.Enemy || enemy.SourceDefinitionKey != DefinitionKey
            || !enemy.SourceKey.StartsWith(SourcePrefix, StringComparison.Ordinal)
            || Parse(enemy.SourceKey[SourcePrefix.Length..]) is not { } build) return null;
        if (build.Branch is not { } code) return EnemyTalentTreeDto.FromProgression(build.Progression, null, [Innate]);
        var branch = Branches[code];
        var talents = new List<EnemyTalentDto> { Innate };
        talents.AddRange(branch.Talents.Take(build.Rank));
        if (build.Final) talents.Add(FinalTalent(code));
        return EnemyTalentTreeDto.FromProgression(build.Progression, branch.Name, talents);
    }

    public static Combatant Create(Build build, string displayName = "Mannequin d’essai", int maxVitality = ReferenceVitality)
    {
        var rupture = build.Branch == "rupture" ? build.Rank : 0;
        var skills = new List<CombatantSkill>();
        // Protective ultimates should be tried before the ordinary guard by the existing AI.
        if (build.Final && build.Branch == "deni")
            skills.Add(Guard("spring", "Sursaut mécanique", 18, 4, cooldown: 3, ultimate: true));
        skills.Add(Strike("strike", Innate.Name, rupture >= 1 ? ReinforcedStrikePower : ReferenceStrikePower, "Neutral"));
        if (rupture >= 2)
            skills.Add(Strike("sweep", "Balayage", rupture >= 4 ? ReinforcedSweepPower : SweepPower, "Rupture",
                shape: TacticalAreaShape.Cross,
                statuses: rupture >= 3 ? [Stat("crack", "Défense fendue", rupture >= 5 ? -4 : -2, CombatStat.Defense)] : [],
                preferCoverage: true, counterGuardSweep: true));
        if (build.Branch == "effroi")
        {
            var effects = new List<SkillStatusEffectSpec> { Stat("fear", "Attaque réduite", build.Rank >= 3 ? -4 : -2, CombatStat.AttackPower) };
            if (build.Rank >= 2) effects.Add(Stat("hesitation", "Hésitation", -2, CombatStat.Speed));
            skills.Add(Strike("creak", "Grincement", build.Rank >= 4 ? ReinforcedCreakPower : CreakPower, "Effroi", magic: true,
                shape: build.Rank >= 5 ? TacticalAreaShape.Cross : TacticalAreaShape.Single, statuses: effects,
                preferUnmarked: build.Rank >= 2, preferCoverage: build.Rank >= 5));
        }
        if (build.Branch == "deni")
            skills.Add(Guard("brace", "Arc-bouté", build.Rank >= 2 ? 10 : 6,
                build.Rank >= 4 ? 4 : build.Rank >= 3 ? 2 : 0, cooldown: build.Rank >= 5 ? 1 : 2));
        if (build.Final && build.Branch == "effroi")
            skills.Add(Strike("spring", "Sursaut mécanique", EffroiFinalPower, "Effroi", magic: true,
                shape: TacticalAreaShape.Diamond, statuses: [Stat("hesitation", "Hésitation", -3, CombatStat.Speed)], ultimate: true,
                preferCoverage: true, preferUnmarked: true));
        if (build.Final && build.Branch == "rupture")
            skills.Add(Strike("spring", "Sursaut mécanique", RuptureFinalPower, "Rupture",
                shape: TacticalAreaShape.Cross, ultimate: true, preferCoverage: true));
        return Combatant.CreateEnemy(SourcePrefix + build.Scenario, displayName, "Guard",
            maxVitality: maxVitality, skills: skills, attackPower: 12, defense: 8, speed: 16,
            magicAttack: 5, mana: 8, sourceDefinitionKey: DefinitionKey, rarity: build.Rarity, talents: build.Progression);
    }

    private static SkillStatusEffectSpec Stat(string key, string name, int magnitude, CombatStat stat, bool self = false) =>
        new(SkillPrefix + key, name, StatusEffectKind.StatModifier, magnitude, 2 * CombatTime.TicksPerTurn,
            Stat: stat, AppliesToActor: self);

    private static CombatantSkill Guard(string key, string name, int power, int bonus, int cooldown, bool ultimate = false) =>
        CombatantSkill.Create(SkillPrefix + key, name, "Guard", "Self", "Guard", 0, 0, power,
            tags: ["visual:guard"], statusEffects: bonus == 0 ? [] : [Stat("reinforced", "Renfort", bonus, CombatStat.Defense, self: true)],
            cooldown: cooldown, isUltimate: ultimate, emotionalRegister: "Deni");

    private static CombatantSkill Strike(string key, string name, int power, string register, bool magic = false,
        TacticalAreaShape shape = TacticalAreaShape.Single, IReadOnlyCollection<SkillStatusEffectSpec>? statuses = null,
        bool ultimate = false, bool preferCoverage = false, bool preferUnmarked = false, bool counterGuardSweep = false)
    {
        var tags = new List<string>(magic ? ["ranged", "visual:staff"] : ["melee", "visual:fist"]);
        if (counterGuardSweep) tags.Add(TacticalCombat.CounterGuardSweepTag);
        if (preferCoverage) tags.Add(TacticalEnemyTurnDriver.PreferCoverage);
        if (preferUnmarked) tags.Add(TacticalEnemyTurnDriver.PreferUnmarkedTargets);
        return CombatantSkill.Create(SkillPrefix + key, name, "Damage", "SingleEnemy", "Damage", 0, 0, power,
            tags: tags, statusEffects: statuses,
            category: magic ? "Magic" : "Physical", tacticalRange: magic ? 4 : 1, tacticalAreaShape: shape,
            cooldown: ultimate ? 3 : 0, isUltimate: ultimate, emotionalRegister: register);
    }
}
