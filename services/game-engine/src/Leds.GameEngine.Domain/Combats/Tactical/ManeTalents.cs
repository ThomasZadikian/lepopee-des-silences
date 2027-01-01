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
    public const string VengeanceSpent = "mane.vengeance.spent";
    public const string Soothing = "mane.compassion.soothing";
    public const string VengeanceDescription = "Pendant 3 tours de Mané, réplique au premier ennemi qui retire des PV à un allié par un coup direct entre deux tours de Mané. Inflige 3 % des PV max de l’allié ou la valeur de ses soins au prochain tour si elle est supérieure. Ne consomme pas ces soins. Coût : 18 mana. Recharge : 3 tours.";
    public const string PityDescription = "Inflige des dégâts magiques à l’ennemi vivant aux PV restants les plus bas. Sur un K.-O. infligé par Pitié, Mané récupère 10 mana et les alliés vivants récupèrent 5 % de leurs PV max. Coût : 20 mana. Recharge : 2 tours.";
    public const string BrotherlyLoveDescription = "Soigne un allié de 25 % de ses PV max. Pendant ses 2 prochains tours, il subit −10 % de dégâts et inflige +10 % de dégâts. Coût : 25 mana. Recharge : 3 tours.";
    public const int CompassionBasePower = 16;
    public const int PityBasePower = 34;
    public const int JudgementBasePower = 30;
    public const int CompassionBurnTurns = 3;
    public const int VengeanceTurns = 3;

    public static string Node(int branch, int rank) => FormattableString.Invariant($"mane.branch-{branch}.{rank}");
    public static bool IsSkill(string key) => key is Compassion or Vengeance or Pity or BrotherlyLove or Judgement or HizumiLightTalents.Prayer or HizumiLightTalents.Halo || HizumiWaterTalents.IsSkill(key);
    public static bool IsFullOwnerTurnCooldown(string key) => key is Vengeance or Pity or BrotherlyLove or Judgement or HizumiLightTalents.Halo || HizumiWaterTalents.IsSkill(key);
    internal static bool ExpiresAtOwnerTurnEnd(string key) =>
        key is VengeanceArmed or CompassionGuard or LoveGuard or JoinedFocus;

    private static readonly HashSet<string> KnownTalentKeys = Enumerable.Range(1, 3)
        .SelectMany(family => Enumerable.Range(1, 5).Select(id => Node(family, id)))
        .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> LegacySkills(IReadOnlyCollection<string> talentKeys)
    {
        var tags = ClassicalTalentLoadout.Read(talentKeys, KnownTalentKeys);
        List<CombatantSkill> skills =
        [
            Create(Compassion, "Compassion", "AllyOrEnemy", "ManeCompassion", 14, CompassionBasePower, tags)
        ];
        if (tags.Length == ClassicalTalentLoadout.FinalRequiredPoints)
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

    public static bool IsRetiredUnionTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==Node(3,i));
    private static readonly HashSet<string> CurrentTalentKeys=KnownTalentKeys.Where(k=>!HizumiLightTalents.IsRetiredTalent(k)&&!HizumiWaterTalents.IsRetiredTalent(k)&&!IsRetiredUnionTalent(k))
        .Concat(Enumerable.Range(1,5).Select(HizumiLightTalents.Light)).Concat(Enumerable.Range(1,5).Select(HizumiWaterTalents.Water)).ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> talentKeys)
    {
        var tags=ClassicalTalentLoadout.Read(talentKeys,CurrentTalentKeys);
        List<CombatantSkill> result=[HizumiLightTalents.PrayerSkill(tags)];
        if(tags.Contains(HizumiLightTalents.Light(3)))result.Add(HizumiLightTalents.HaloSkill(tags));
        if(tags.Contains(HizumiWaterTalents.Water(1)))result.Add(HizumiWaterTalents.ShieldSkill(tags));
        if(tags.Contains(HizumiWaterTalents.Water(3)))result.Add(HizumiWaterTalents.SerenitySkill(tags));
        if(tags.Contains(HizumiWaterTalents.Water(5)))result.Add(HizumiWaterTalents.WaveSkill(tags));
        return result;
    }

    private static CombatantSkill Create(string key, string name, string target, string effect, int mana,
        int power, string[] tags, int cooldown = 0, TacticalAreaShape area = TacticalAreaShape.Single) =>
        CombatantSkill.Create(key, name, key is Vengeance ? "Buff" : key is BrotherlyLove ? "Heal" : "Damage",
            target, effect, mana, 0, power, tags: tags, category: "Magic",
            tacticalAreaShape: area, cooldown: cooldown, emotionalRegister: "Rupture");

    public static bool Has(CombatantSkill skill, int branch, int rank) => skill.Tags.Contains(Node(branch, rank));

    public static int CompassionHealingPercent(CombatantSkill skill) =>
        Has(skill, 3, 1) ? 6 : Has(skill, 1, 1) ? 20 : 15;

    public static int ExtraManaForTarget(CombatantSkill skill, bool allyTarget) =>
        (skill.Key is Compassion or HizumiLightTalents.Prayer) && skill.ManaCost > 0 && (allyTarget ? Has(skill, 1, 2) : Has(skill, 2, 3)) ? 3 : 0;

    public static decimal CompassionAttackMultiplier(CombatantSkill skill) =>
        Has(skill, 2, 3) ? 1.15m : 1m;

    public static bool IsPrivateStatus(string key) => key == VengeanceSpent;

    public static int ReduceNextPeriodicDamage(Combatant target, int incoming)
    {
        if (incoming <= 0 || Effect(target, Soothing) is null) return incoming;
        target.RemoveStatusEffect(Soothing);
        return Percent(incoming, 75);
    }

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
        if (skill.Key is not (Compassion or HizumiLightTalents.Prayer)) return null;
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
            HizumiLightTalents.Prayer when target.Side==actor.Side => Has(skill,3,1)?HealForm(skill,6):HizumiLightTalents.HealForm(skill),
            HizumiLightTalents.Prayer=>DamageForm(skill),
            HizumiLightTalents.Halo=>HizumiLightTalents.HealForm(skill),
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

    public static void ApplyStatus(TacticalCombat battle, Combatant target, Combatant caster, CombatantSkill skill,
        string key, string display, StatusEffectKind kind, int amount, int turns, CombatStat stat = CombatStat.None,
        bool baseStatPercent = false, bool percentOfMax = false, int extraFlatHealingTicks = 0)
    {
        var periodic = kind is StatusEffectKind.DamageOverTime or StatusEffectKind.HealOverTime;
        var duration = turns * CombatTime.TicksPerTurn + (periodic ? 0 : 1);
        target.ReplaceStatusEffect(CombatStatusEffect.Create(key, display, kind, battle.StatusClockFor(target.Id.Value),
            duration, amount, tickInterval: periodic ? CombatTime.TicksPerTurn : 0, stat: stat,
            isMagnitudePercentOfBaseStat: baseStatPercent, isMagnitudePercentOfMax: percentOfMax,
            sourceCombatantId: caster.Id.Value, sourceActionName: skill.DisplayName, sourceCasterName: caster.DisplayName,
            extraFlatHealingTicks: extraFlatHealingTicks));
    }

    public static decimal IncomingDamageMultiplier(Combatant target) =>
        (Effect(target, CompassionGuard) is null ? 1m : .95m) * (Effect(target, LoveGuard) is null ? 1m : .90m);

    public static decimal DirectDamageMultiplier(Combatant actor, Combatant? target) =>
        (target is null ? 1m : IncomingDamageMultiplier(target)) * (Effect(actor, LoveGuard) is null ? 1m : 1.10m);

    public static int Percent(int amount, int percent) =>
        (int)Math.Round(amount * (decimal)percent / 100m, MidpointRounding.AwayFromZero);

    public static string? Description(CombatantSkill skill)
    {
        if(HizumiLightTalents.Description(skill) is {} light)return light;
        if(HizumiWaterTalents.Description(skill) is {} water)return water;
        return skill.Key switch
        {
            Compassion => DescribeCompassion(skill),
            Vengeance => VengeanceDescription,
            Pity => PityDescription,
            BrotherlyLove => BrotherlyLoveDescription,
            Judgement => "Rend 25 % de leurs PV et de leur mana max aux alliés vivants. Inflige des dégâts magiques à tous les ennemis vivants.",
            _ => null
        };
    }

    private static string DescribeCompassion(CombatantSkill skill)
    {
        var recipient = Has(skill, 3, 1) ? "à chaque allié vivant" : "à l’allié ciblé";
        var description = $"Rend {CompassionHealingPercent(skill)} % de ses PV max {recipient}. Sur un ennemi, inflige des dégâts magiques.";
        if (Has(skill, 2, 3)) description += " Sur un ennemi : +15 % de dégâts, +3 mana.";
        if (Has(skill, 1, 2)) description += " Sur un allié : ajoute à la cible la moitié du soin calculé, répartie sur 5 tours, pour 3 mana de plus.";
        if (Has(skill, 1, 3)) description += " Un autre allié soigné, sous la moitié de son mana, récupère 10 % de son mana max.";
        if (Has(skill, 2, 1)) description += " Les autres ennemis du rang reçoivent 25 % des dégâts infligés à la cible.";
        if (Has(skill, 2, 2)) description += " Chaque ennemi touché subit, par tour pendant 3 tours, 10 % des PV que le coup lui a retirés.";
        if (Has(skill, 3, 2)) description += " Les alliés qui récupèrent des PV subissent 5 % de dégâts en moins pendant 2 tours.";
        if (Has(skill, 3, 3)) description += " La cible choisie sous 35 % de PV avant le soin reçoit 5 points de garde.";
        if (Has(skill, 1, 5)) description += " Après un soin effectif sur la cible choisie, réduit de 25 % son prochain dégât périodique dans les 2 tours.";
        if (Has(skill, 2, 5)) description += " Si Compassion met un ennemi K.-O., une fois par lancer, soigne l’allié au plus faible pourcentage de PV pour 5 % de ses PV max.";
        if (Has(skill, 3, 5)) description += " Un soin effectif sur la cible choisie lui donne +25 % de focus pour 2 tours.";
        return description;
    }
}
