using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Combat descriptors and shared status rules for Mané's active talent constellation.</summary>
public static class ManeTalents
{
    public const string Compassion = "skill.mane.compassion";
    public const string Vengeance = "skill.mane.vengeance";
    public const string Pity = "skill.mane.pity";
    public const string BrotherlyLove = "skill.mane.brotherly-love";
    public const string Judgement = "skill.mane.judgement";
    public const string Final = "mane.final";
    public const string CompassionRegeneration = "mane.compassion.regeneration";
    public const string CompassionBurn = "mane.compassion.burn";
    public const string CompassionGuard = "mane.compassion.guard";
    public const string LoveGuard = "mane.brotherly-love.guard";
    public const string JoinedFocus = "mane.brotherly-love.focus";
    public const string VengeanceArmed = "mane.vengeance.armed";
    public const string VengeanceWound = "mane.vengeance.wound";
    public const int CompassionBasePower = 16;
    public const int PityBasePower = 34;
    public const int JudgementBasePower = 30;
    public const int CompassionBurnTurns = 3;
    public const int VengeanceTurns = 3;

    public static string Node(int branch, int rank) => FormattableString.Invariant($"mane.branch-{branch}.{rank}");
    public static bool IsSkill(string key) => key is Compassion or Vengeance or Pity or BrotherlyLove or Judgement;
    public static bool IsFullOwnerTurnCooldown(string key) => key is Vengeance or Pity or BrotherlyLove or Judgement;
    internal static bool ExpiresAtOwnerTurnEnd(string key) =>
        key is VengeanceArmed or CompassionGuard or LoveGuard or JoinedFocus;

    private static readonly HashSet<string> KnownTalentKeys = Enumerable.Range(1, 3)
        .SelectMany(family => Enumerable.Range(1, 5).Select(id => Node(family, id)))
        .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> talentKeys)
    {
        var tags = ClassicalTalentLoadout.Read(talentKeys, KnownTalentKeys);
        var extraMana = (tags.Contains(Node(1, 2)) ? 3 : 0)
            + (tags.Contains(Node(2, 3)) ? 3 : 0)
            + (tags.Contains(Node(3, 3)) ? 4 : 0);

        List<CombatantSkill> skills =
        [
            Create(Compassion, "Compassion", "AllyOrEnemy", "ManeCompassion", 14 + extraMana, CompassionBasePower, tags)
        ];
        if (tags.Length >= ClassicalTalentLoadout.TechniqueRequiredPoints)
        {
            if (tags.Contains(Node(1, 4)))
                skills.Add(Create(Vengeance, "Vengeance", "Self", "ManeVengeance", 18, 0, tags, cooldown: 3));
            else if (tags.Contains(Node(2, 4)))
                skills.Add(Create(Pity, "Pitié", "SingleEnemy", "ManePity", 20, PityBasePower, tags, cooldown: 2));
            else if (tags.Contains(Node(3, 4)))
                skills.Add(Create(BrotherlyLove, "Amour fraternel", "SingleAlly", "ManeBrotherlyLove", 25, 25, tags, cooldown: 3));
        }
        if (tags.Length == ClassicalTalentLoadout.FinalRequiredPoints && talentKeys.Contains(Final))
            skills.Add(Create(Judgement, "Jugement", "Self", "ManeJudgement", 25, JudgementBasePower, tags,
                cooldown: 4, area: TacticalAreaShape.Map));

        return skills;
    }

    private static CombatantSkill Create(string key, string name, string target, string effect, int mana,
        int power, string[] tags, int cooldown = 0, TacticalAreaShape area = TacticalAreaShape.Single) =>
        CombatantSkill.Create(key, name, key is Vengeance ? "Buff" : key is BrotherlyLove ? "Heal" : "Damage",
            target, effect, mana, 0, power, tags: tags, category: "Magic",
            tacticalAreaShape: area, cooldown: cooldown, emotionalRegister: "Rupture");

    public static bool Has(CombatantSkill skill, int branch, int rank) => skill.Tags.Contains(Node(branch, rank));

    public static int CompassionHealingPercent(CombatantSkill skill)
    {
        // Group healing replaces the 15% base, but does not erase any additive
        // healing talent picked on a different ring.
        var basePercent = !Has(skill, 3, 1) ? 15 : Has(skill, 3, 3) ? 10 : 6;
        return basePercent + (Has(skill, 1, 1) ? 5 : 0) + (Has(skill, 2, 3) ? 10 : 0);
    }

    private static int CompassionDamageBonus(CombatantSkill skill) =>
        (Has(skill, 1, 1) ? 5 : 0) + (Has(skill, 2, 3) ? 10 : 0);

    public static decimal CompassionAttackMultiplier(CombatantSkill skill) =>
        1m + CompassionDamageBonus(skill) / 100m;

    public static IEnumerable<Combatant> PityTargets(TacticalCombat battle, Combatant actor) =>
        battle.Allies.Concat(battle.Enemies)
            .Where(other => other.Side != actor.Side && !other.IsDefeated)
            .OrderBy(other => other.CurrentVitality)
            .ThenBy(other => battle.PositionOf(other.Id.Value).Slot)
            .ThenBy(other => other.Id.Value)
            .Take(1);

    public static IReadOnlyCollection<Combatant>? ExpandTargets(
        TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant center)
    {
        if (skill.Key != Compassion) return null;
        if (center.Side == actor.Side && Has(skill, 3, 1))
            return [center, .. battle.Allies.Concat(battle.Enemies).Where(unit =>
                unit.Side == actor.Side && unit != center && !unit.IsDefeated)];
        if (center.Side != actor.Side && Has(skill, 2, 1))
            return [center, .. battle.Allies.Concat(battle.Enemies).Where(unit =>
                unit.Side == center.Side && unit != center && !unit.IsDefeated
                && battle.RankOf(unit) == battle.RankOf(center))];
        return null;
    }

    public static CombatantSkill PreviewSkill(Combatant actor, CombatantSkill skill, Combatant target) =>
        skill.Key switch
        {
            Compassion when target.Side == actor.Side => HealForm(skill, CompassionHealingPercent(skill)),
            Compassion or Pity => DamageForm(skill),
            BrotherlyLove => HealForm(skill, 25),
            Judgement when target.Side == actor.Side => HealForm(skill, 25),
            Judgement => DamageForm(skill),
            _ => skill
        };

    public static CombatantSkill HealForm(CombatantSkill skill, int percent) =>
        CombatantSkill.Create(skill.Key, skill.DisplayName, "Heal", "SingleAlly", "Heal",
            skill.ManaCost, 0, percent, tags: skill.Tags, category: "Magic",
            basePowerIsPercentOfMaxVitality: true, cooldown: skill.Cooldown,
            emotionalRegister: skill.EmotionalRegister);

    public static CombatantSkill DamageForm(CombatantSkill skill) =>
        CombatantSkill.Create(skill.Key, skill.DisplayName, "Damage",
            skill.Key == Judgement ? "AllEnemies" : "SingleEnemy", "Damage",
            skill.ManaCost, 0, skill.BasePower, tags: skill.Tags, category: "Magic",
            tacticalAreaShape: skill.TacticalAreaShape, cooldown: skill.Cooldown,
            emotionalRegister: skill.EmotionalRegister);

    public static CombatStatusEffect? Effect(Combatant target, string key) =>
        target.StatusEffects.FirstOrDefault(effect => effect.Key == key);

    public static void RemoveRegeneration(Combatant target)
    {
        target.RemoveStatusEffect(CompassionRegeneration);
        target.RemoveStatusEffect(CompassionRegeneration + ".remainder");
    }

    public static void ApplyStatus(TacticalCombat battle, Combatant target, Combatant caster, CombatantSkill skill,
        string key, string display, StatusEffectKind kind, int amount, int turns, CombatStat stat = CombatStat.None,
        bool baseStatPercent = false, bool percentOfMax = false)
    {
        var periodic = kind is StatusEffectKind.DamageOverTime or StatusEffectKind.HealOverTime;
        var duration = turns * CombatTime.TicksPerTurn + (periodic ? 0 : 1);
        target.ReplaceStatusEffect(CombatStatusEffect.Create(key, display, kind, battle.StatusClockFor(target.Id.Value),
            duration, amount, tickInterval: periodic ? CombatTime.TicksPerTurn : 0, stat: stat,
            isMagnitudePercentOfBaseStat: baseStatPercent, isMagnitudePercentOfMax: percentOfMax,
            sourceCombatantId: caster.Id.Value, sourceActionName: skill.DisplayName, sourceCasterName: caster.DisplayName));
    }

    public static decimal IncomingDamageMultiplier(Combatant target) =>
        (Effect(target, CompassionGuard) is null ? 1m : .95m) * (Effect(target, LoveGuard) is null ? 1m : .90m);

    public static decimal DirectDamageMultiplier(Combatant actor, Combatant target) =>
        IncomingDamageMultiplier(target) * (Effect(actor, LoveGuard) is null ? 1m : 1.10m);

    public static int Percent(int amount, int percent) =>
        (int)Math.Round(amount * (decimal)percent / 100m, MidpointRounding.AwayFromZero);

    public static string? Description(CombatantSkill skill)
    {
        return skill.Key switch
        {
            Compassion => DescribeCompassion(skill),
            Vengeance => "Pendant 3 tours, quand un ennemi touche un allié qui bénéficie d’un soin sur la durée, "
                + "il subit l’équivalent d’un tour de ces soins."
                + (Has(skill, 1, 5) ? " Il perd ensuite 1 % de ses PV max par tour pendant 5 tours." : ""),
            Pity => "Inflige des dégâts magiques à l’ennemi vivant qui a le moins de PV restants."
                + (Has(skill, 2, 5) ? " Si Pitié met la cible K.-O., Mané récupère 25 % de son mana max et les alliés récupèrent 5 % de leurs PV max." : ""),
            BrotherlyLove => "Rend 25 % de ses PV max à un allié. Pendant 2 tours, cet allié subit 10 % de dégâts en moins et en inflige 10 % de plus."
                + (Has(skill, 3, 5) ? " Si cet allié bénéficie aussi de la protection de Compassion, il gagne 25 % de focus pendant 3 tours." : ""),
            Judgement => "Rend 25 % de leurs PV et de leur mana max aux alliés vivants. Inflige des dégâts magiques à tous les ennemis vivants.",
            _ => null
        };
    }

    private static string DescribeCompassion(CombatantSkill skill)
    {
        var recipient = Has(skill, 3, 1) ? "à chaque allié vivant" : "à l’allié ciblé";
        var description = $"Rend {CompassionHealingPercent(skill)} % de ses PV max {recipient}. Sur un ennemi, inflige des dégâts magiques.";
        var damageBonus = CompassionDamageBonus(skill);
        if (damageBonus > 0)
            description += $" Dégâts de Compassion : +{damageBonus} %.";
        if (Has(skill, 1, 2)) description += " Ajoute la moitié du soin calculé, répartie sur les 5 prochains tours.";
        if (Has(skill, 1, 3)) description += " Une cible bénéficiant déjà d’un soin sur la durée récupère 10 % de son mana max.";
        if (Has(skill, 2, 1)) description += " Les autres ennemis du rang reçoivent 25 % des dégâts infligés à la cible.";
        if (Has(skill, 2, 2)) description += " Chaque ennemi touché subit, par tour pendant 3 tours, 10 % des dégâts que Compassion lui a infligés.";
        if (Has(skill, 3, 2)) description += " Les alliés soignés subissent 5 % de dégâts en moins pendant 2 tours.";
        if (Has(skill, 3, 3)) description += " Chaque allié récupère aussi 2 % de son mana max.";
        return description;
    }
}
