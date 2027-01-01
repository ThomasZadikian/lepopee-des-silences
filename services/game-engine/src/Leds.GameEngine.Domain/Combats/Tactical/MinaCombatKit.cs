using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Descriptors and durable effects for Mina. An invocation is never a combatant.</summary>
public static class MinaCombatKit
{
    public const string StandProud = "skill.mina.stand-proud";
    public const string Miniature = "skill.mina.miniature";
    public const string TheWorld = "skill.mina.the-world";
    public const string Restoration = "skill.mina.restoration";
    public const string GoldExperience = "skill.mina.gold-experience";

    public const string EchoName = "Rémanence";
    public const string SentinelEchoName = "Écho sentinelle";
    public const string LostBeatName = "Temps dérobé";
    public const string RecompositionName = "Recomposition";
    public const string GoldTrailName = "Sillage d’or";
    public const int EchoPower = 15;
    public const int RecompositionPower = 20;
    public const string BuriedEchoesFamily = "Échos enfouis";
    public const string OffbeatFamily = "Contretemps";
    public const string BindingFamily = "Raccommodage";

    public const string PrimaryBomb = "mina.bomb";
    public const string SpreadBombPrefix = "mina.bomb.spread.";
    public const string MiniatureMark = "mina.miniature";
    public const string MiniatureTrace = "mina.miniature.trace";
    public const string WorldSlow = "mina.world.slow";
    public const string WorldWeakness = "mina.world.weakness";
    public const string WorldStop = "mina.world.stop";
    public const string WorldExposure = "mina.world.exposure";
    public const string DiamondDrift = "mina.diamond.drift";
    public const string DiamondImmobile = "mina.diamond.immobile";
    public const string DiamondExposure = "mina.diamond.exposure";
    public const string GoldGuard = "mina.gold.guard";
    public const string GoldHeal = "mina.gold.heal";
    public const string GoldDamage = "mina.gold.damage";

    public static string? Description(CombatantSkill skill)
    {
        if(MinaEarthTalents.Description(skill) is {} earth)return earth;
        if(MinaWindTalents.Description(skill) is {} wind)return wind;
        if(MinaDarkTalents.Description(skill) is {} dark)return dark;
        if (skill.Key == StandProud)
        {
            List<string> rules = [skill.Tags.Contains("mina.the-world.1")
                ? "L’ourson inflige des dégâts physiques à un ennemi à portée normale. Dégâts +15 %."
                : "L’ourson inflige des dégâts physiques à un ennemi, quel que soit son rang."];
            if (skill.Tags.Contains(MinaDarkTalents.Dark(1))) rules.Add("Ombre d’Ourson : dégâts Ténèbres, puis une copie frappe la même cible pour 25 % des PV réellement perdus.");
            if (skill.Tags.Contains(MinaWindTalents.Wind(1))) rules.Add("Couperets : dégâts de Vent, 15 % de chances de Saignement sur une frappe réussie.");
            if (skill.Tags.Contains(MinaWindTalents.Wind(3))) rules.Add("Blessures profondes : +10 % de dégâts directs contre une cible qui saigne déjà.");
            if (skill.Tags.Contains(MinaEarthTalents.Earth(2))) rules.Add("Brise-garde : +4 de puissance contre une cible qui possède de la garde.");
            if (skill.Tags.Contains("mina.killer-queen.1")) rules.Add("Pose une bombe qui explose après 3 tours et inflige 50 % des dégâts du coup initial.");
            if (skill.Tags.Contains("mina.killer-queen.2")) rules.Add("L’explosion pose une bombe sur les autres ennemis du même rang et des rangs adjacents. Après 2 tours, elle inflige 25 % des dégâts de l’explosion d’origine et ne se propage pas.");
            if (skill.Tags.Contains("mina.killer-queen.3")) rules.Add("Sur une cible déjà porteuse d’une bombe, en ajoute une qui explose en même temps et inflige les mêmes dégâts.");
            if (skill.Tags.Contains("mina.the-world.2")) rules.Add("Pendant 2 tours, la cible perd 25 % de vitesse et subit 10 % de dégâts en plus.");
            if (skill.Tags.Contains("mina.the-world.3")) rules.Add("Tant que le ralentissement est actif, chaque tentative d’attaque contre Mina réduit encore la vitesse de la cible de 10 %.");
            if (skill.Tags.Contains("mina.crazy-diamond.2")) rules.Add("Sur un allié, rend 10 % de ses PV maximum. Si Mina a moins de 35 % de ses PV maximum, applique un effet aléatoire : −10 % d’attaque pendant 2 tours, 1 % des PV maximum perdu chaque tour pendant 5 tours, ou déplacement d’un rang au début du prochain tour de l’allié.");
            if (skill.Tags.Contains("mina.crazy-diamond.3")) rules.Add("Un allié soigné sans effet secondaire gagne 5 % d’attaque pendant 2 tours.");
            return string.Join(" ", rules);
        }
        return skill.Key switch
        {
            Miniature => "Marque un ennemi jusqu’à la fin du combat. La prochaine fois qu’il attaque Mina, la miniature explose avant l’attaque et lui inflige les dégâts d’une attaque physique normale de Mina, mitigés par sa défense physique. Mina subit 25 % de dégâts en moins sur cette attaque."
                + (skill.Tags.Contains("mina.killer-queen.5") ? " Après l’explosion, la cible subit tous les 3 tours 25 % des dégâts de l’explosion, jusqu’à la fin du combat." : ""),
            TheWorld => "Fait passer le prochain tour de chaque ennemi. Rémanence ignore les rangs jusqu’à la fin du prochain tour de Mina."
                + (skill.Tags.Contains("mina.the-world.5") ? " Chaque coup infligé à un ennemi dont le temps est figé ajoute 5 % de dégâts subis pendant 2 tours." : ""),
            Restoration => "L’ourson inflige des dégâts physiques à un ennemi. Pendant 3 tours, la cible ne peut pas changer de rang volontairement et subit 15 % de dégâts en plus."
                + (skill.Tags.Contains("mina.crazy-diamond.5") ? " Déplace la cible au rang avant à l’impact." : ""),
            GoldExperience => "Jusqu’à la fin du combat, un allié récupère 5 % de ses PV maximum par tour, ou un ennemi subit 2 % de ses PV maximum en dégâts par tour. Cumulable. Si Mina a moins de 10 % de ses PV maximum, protège Mina à la place : annule les dégâts de la prochaine attaque qui la touche, même en zone, et renvoie 10 % de ces dégâts à l’attaquant.",
            _ => null
        };
    }

    public static bool IsClassSkill(string skillKey) => skillKey is StandProud or Miniature or TheWorld or Restoration or GoldExperience || MinaEarthTalents.IsSkill(skillKey)||skillKey==MinaWindTalents.Whirlwind||MinaDarkTalents.IsSkill(skillKey);

    public static bool IsFullOwnerTurnCooldown(string skillKey) =>
        skillKey is Miniature or TheWorld or Restoration or GoldExperience || MinaEarthTalents.IsSkill(skillKey)||skillKey==MinaWindTalents.Whirlwind||MinaDarkTalents.IsSkill(skillKey);

    private static readonly HashSet<string> KnownTalentKeys = new[] { "killer-queen", "the-world", "crazy-diamond", "earth", "wind", "dark" }
        .SelectMany(family => Enumerable.Range(1, 5).Select(id => $"mina.{family}.{id}"))
        .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> selectedKeys)=>
        LegacySkills(selectedKeys.Where(key=>key!="mina.final").ToArray());

    public static IReadOnlyCollection<CombatantSkill> LegacySkills(IReadOnlyCollection<string> selectedKeys)
    {
        var selected = ClassicalTalentLoadout.Read(selectedKeys, KnownTalentKeys);
        IReadOnlyCollection<string> talentKeys = selected.Length == ClassicalTalentLoadout.FinalRequiredPoints && selectedKeys.Contains("mina.final")
            ? [.. selected, "mina.final"] : selected;
        var world = talentKeys.Contains("mina.the-world.1");
        var diamondHeal = talentKeys.Contains("mina.crazy-diamond.2");
        List<CombatantSkill> result =
        [
            CombatantSkill.Create(StandProud, EchoName, "Damage", diamondHeal ? "AllyOrEnemy" : "SingleEnemy",
                "Damage", 12, 0, EchoPower, tags: [world ? "melee" : "ranged", .. talentKeys],
                category: "Physical", tacticalRange: world ? 1 : 3, emotionalRegister: talentKeys.Contains(MinaDarkTalents.Dark(1))?"Darkness":talentKeys.Contains(MinaWindTalents.Wind(1))?"Wind":talentKeys.Any(MinaEarthTalents.IsRetiredTalent)||talentKeys.Any(MinaWindTalents.IsRetiredTalent)?"Folie":"Neutral"),
        ];
        result.AddRange(MinaEarthTalents.Skills(talentKeys));
        result.AddRange(MinaWindTalents.Skills(talentKeys));
        result.AddRange(MinaDarkTalents.Skills(talentKeys));
        if (selected.Length >= ClassicalTalentLoadout.TechniqueRequiredPoints)
        {
            if (talentKeys.Contains("mina.killer-queen.4"))
                result.Add(CombatantSkill.Create(Miniature, SentinelEchoName, "Debuff", "SingleEnemy",
                    "MinaMiniature", 16, 0, 0, tags: talentKeys, category: "Magic", cooldown: 3, emotionalRegister: "Folie"));
            else if (talentKeys.Contains("mina.the-world.4"))
                result.Add(CombatantSkill.Create(TheWorld, LostBeatName, "Debuff", "Self",
                    "MinaTheWorld", 25, 0, 0, tags: talentKeys, category: "Magic", cooldown: 5, emotionalRegister: "Folie"));
            else if (talentKeys.Contains("mina.crazy-diamond.4"))
                result.Add(CombatantSkill.Create(Restoration, RecompositionName, "Damage", "SingleEnemy",
                    "Damage", 15, 0, RecompositionPower, tags: ["ranged", .. talentKeys], category: "Physical", tacticalRange: 3, cooldown: 3, emotionalRegister: "Folie"));
        }
        if (talentKeys.Contains("mina.final"))
            result.Add(CombatantSkill.Create(GoldExperience, GoldTrailName, "Buff", "AllyOrEnemy",
                "MinaGoldExperience", 25, 0, 0, category: "Magic", cooldown: 4, emotionalRegister: "Folie"));
        return result;
    }

    public static bool Talent(Combatant actor, string branch, int rank) =>
        actor.PermanentSkills.Any(skill => skill.Key == StandProud && skill.Tags.Contains($"mina.{branch}.{rank}"));

    public static bool IsCritical(Combatant actor) => (long)actor.CurrentVitality * 100 < (long)actor.MaxVitality * 10;

    public static bool HasStandProud(Combatant actor) => actor.PermanentSkills.Any(skill => skill.Key == StandProud);

    public static bool CanIgnoreRank(Combatant actor, CombatantSkill skill) =>
        MinaEarthTalents.IsPhysicalEarthAction(skill) || skill.Key==MinaWindTalents.Whirlwind || skill.Key == Restoration || (skill.Key == StandProud && (!Talent(actor, "the-world", 1)
            || Find(actor, WorldStop) is not null));

    public static CombatStatusEffect? Find(Combatant target, string key) =>
        target.StatusEffects.FirstOrDefault(effect => effect.Key == key);

    public static int Percent(int amount, int percent) =>
        (int)Math.Round(amount * (decimal)percent / 100, MidpointRounding.AwayFromZero);

    public static decimal IncomingDamageMultiplier(Combatant target) =>
        1m + ((Find(target, WorldWeakness)?.Magnitude ?? 0)
            + (Find(target, WorldExposure)?.Magnitude ?? 0)
            + (Find(target, DiamondExposure)?.Magnitude ?? 0)) / 100m;

    public static decimal OutgoingDamageMultiplier(Combatant actor, CombatantSkill skill) =>
        (skill.Key == StandProud && Talent(actor, "the-world", 1) ? 1.15m : 1m)*MinaDarkTalents.DamageMultiplier(actor);

    public static bool BlocksRankMovement(Combatant target) => Find(target, DiamondImmobile) is not null;

    public static CombatantSkill StandProudHealing(CombatantSkill original) => CombatantSkill.Create(
        StandProud, original.DisplayName, "Heal", "SingleAlly", "Heal", original.ManaCost, 0, 10,
        tags: original.Tags, category: "Magic", basePowerIsPercentOfMaxVitality: true, emotionalRegister: "Folie");

    public readonly record struct StartingPassive(string Key, string Name, CombatStat Stat, int Percent);

    public static IReadOnlyCollection<StartingPassive> StartingPassives(IReadOnlyCollection<string> talentKeys)
    {
        if (talentKeys.Contains("mina.the-world.1"))
            return
            [
                new("mina.world.speed", $"{OffbeatFamily} : Vitesse", CombatStat.Speed, 10),
                new("mina.world.defense", $"{OffbeatFamily} : Défense physique", CombatStat.Defense, 10),
                new("mina.world.magic-defense", $"{OffbeatFamily} : Défense magique", CombatStat.MagicDefense, 10),
            ];
        if (talentKeys.Contains("mina.crazy-diamond.1"))
            return
            [
                new("mina.diamond.attack", $"{BindingFamily} : Attaque physique", CombatStat.AttackPower, 25),
                new("mina.diamond.speed", $"{BindingFamily} : Vitesse", CombatStat.Speed, 15),
            ];
        return [];
    }

    public static void ApplyPassives(TacticalCombat battle, Combatant actor)
    {
        var talentKeys = actor.PermanentSkills.FirstOrDefault(skill => skill.Key == StandProud)?.Tags ?? [];
        foreach (var passive in StartingPassives(talentKeys))
            ApplyStatus(battle, actor, actor, passive.Key, passive.Name, passive.Percent,
                stat: passive.Stat, isStatPercent: true);
    }

    public static void ApplyStatus(TacticalCombat battle, Combatant target, Combatant source, string key, string name,
        int amount = 0, int turns = 0, StatusEffectKind kind = StatusEffectKind.StatModifier,
        CombatStat stat = CombatStat.None, bool isStatPercent = false, bool isMaxVitalityPercent = false,
        int tickEveryTurns = 0, bool addMagnitude = false,
        string? action = null)
    {
        if (target.IsDefeated) return;
        var prior = Find(target, key);
        var clock = battle.StatusClockFor(target.Id.Value);
        var effect = CombatStatusEffect.Create(key, name, kind, clock,
            turns * CombatTime.TicksPerTurn + (tickEveryTurns > 0 ? 0 : 1),
            magnitude: (tickEveryTurns == 0 && addMagnitude ? prior?.Magnitude ?? 0 : 0) + amount,
            tickInterval: tickEveryTurns * CombatTime.TicksPerTurn, stat: stat,
            isMagnitudePercentOfBaseStat: isStatPercent, isMagnitudePercentOfMax: isMaxVitalityPercent,
            isPermanent: turns == 0, sourceCombatantId: source.Id.Value, sourceActionName: action ?? name,
            sourceCasterName: source.DisplayName);
        // Periodic vitality statuses now share the same stacking and expiry rule.
        target.ReplaceStatusEffect(effect);
    }

    public static CombatStatusEffect? Consume(Combatant target, string key)
    {
        var status = Find(target, key);
        if (status is not null) target.RemoveStatusEffect(key);
        return status;
    }
}
