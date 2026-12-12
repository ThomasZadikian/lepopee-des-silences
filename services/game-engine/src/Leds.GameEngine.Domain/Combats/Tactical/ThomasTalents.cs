using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public static class ThomasTalents
{
    public const string Analyst = "skill.thomas.analyst";
    public const string Erudition = "skill.thomas.erudition";
    public const string Link = "skill.thomas.mutual-link";
    public const string Alteration = "skill.thomas.alteration";
    public const string SupportStrike = "skill.thomas.mutual-strike";
    public const string Analyzed = "thomas.analyzed";
    public const string AllyProtection = "thomas.ally-protection";
    public const string Altered = "thomas.altered";
    public const string AlteredNeutral = "thomas.altered-neutral";
    public const string LinkEffect = "thomas.link";
    public const int AnalystPower = 11;
    public const int AnalysisProtectionTurns = 4;
    public const int LinkTurns = 4;
    public const int AlterationTurns = 3;

    public static string Node(int branch, int rank) => FormattableString.Invariant($"thomas.branch-{branch}.{rank}");
    public static bool IsSkill(string key) => key is Analyst or Erudition or Link or Alteration or SupportStrike;
    public static bool Has(Combatant actor, int branch, int rank) => actor.PermanentSkills.Any(
        skill => skill.Key == Analyst && skill.Tags.Contains(Node(branch, rank)));
    public static bool IsThomas(Combatant actor) => actor.Side == CombatantSide.Player
        && actor.PermanentSkills.Any(skill => skill.Key == Analyst);

    private static readonly HashSet<string> KnownTalentKeys = Enumerable.Range(1, 2)
        .SelectMany(family => Enumerable.Range(1, 5).Select(id => Node(family, id)))
        .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> talentKeys)
    {
        var tags = ClassicalTalentLoadout.Read(talentKeys, KnownTalentKeys);
        List<CombatantSkill> result = [Create(Analyst, "Analyste", "Damage",
            tags.Contains(Node(2, 1)) ? "AllyOrEnemy" : "SingleEnemy", "ThomasAnalyst", 8, AnalystPower, tags)];
        var reachedTechnique = tags.Length >= ClassicalTalentLoadout.TechniqueRequiredPoints;
        var erudition = reachedTechnique && tags.Contains(Node(1, 4));
        if (erudition)
            result.Add(Create(Erudition, "Érudition", "Support", "SingleEnemy", "ThomasErudition", 14, 0,
                tags, cooldown: 2, area: TacticalAreaShape.Cross));
        if (tags.Contains(Node(2, 1)) && tags.Contains(Node(2, 2)))
            result.Add(Create(Link, "Lien mutuel", "Buff", "SingleAlly", "ThomasLink", 14, 0, tags, cooldown: 3));
        if (reachedTechnique && !erudition && tags.Contains(Node(2, 4)))
            result.Add(Create(Alteration, "Altération", "Debuff", "SingleEnemy", "ThomasAlteration", 18, 0, tags, cooldown: 3));
        return result;
    }

    private static CombatantSkill Create(string key, string name, string kind, string target, string effect, int mana,
        int power, string[] tags, int cooldown = 0, TacticalAreaShape area = TacticalAreaShape.Single) =>
        CombatantSkill.Create(key, name, kind, target, effect, mana, 0, power, tags: tags, category: "Magic",
            tacticalAreaShape: area, cooldown: cooldown, emotionalRegister: "Memoire");

    public static CombatantSkill AnalystDamage(CombatantSkill original) => Create(
        Analyst, original.DisplayName, "Damage", "SingleEnemy", "Damage",
        original.ManaCost, original.BasePower, [.. original.Tags]);

    public static CombatantSkill MutualStrike(bool forcedWeak) => CombatantSkill.Create(SupportStrike, "Attaque mutuelle",
        "Damage", "SingleEnemy", "Damage", 0, 0, 12, tags: forcedWeak ? ["thomas.force-weak"] : [],
        category: "Physical", emotionalRegister: "Neutral");

    public static CombatStatusEffect? Effect(Combatant target, string key) =>
        target.StatusEffects.FirstOrDefault(effect => effect.Key == key);

    // Values 0–5 are historical contiguous ranks, still readable on existing battles.
    private const int MixedAnalysisMask = 1 << 3;

    private static bool HasAnalysisEffect(int magnitude, int rank) =>
        (magnitude & MixedAnalysisMask) == 0 ? magnitude >= rank : (magnitude & (1 << (rank - 1))) != 0;

    public static bool GrantsSharedWeakness(int magnitude) => HasAnalysisEffect(magnitude, 2);

    public static void MarkAnalyzed(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill)
    {
        var effects = MixedAnalysisMask;
        for (var rank = 1; rank <= 3; rank++)
            if (Has(actor, 1, rank))
                effects |= 1 << (rank - 1);
        target.ReplaceStatusEffect(CombatStatusEffect.Create(Analyzed, "Analysé", StatusEffectKind.StatModifier,
            battle.StatusClockFor(target.Id.Value), durationTicks: 1, magnitude: effects, isPermanent: true,
            sourceCombatantId: actor.Id.Value, sourceActionName: skill.DisplayName, sourceCasterName: actor.DisplayName));
    }

    public static void Bind(TacticalCombat battle, Combatant actor, Combatant partner, CombatantSkill skill)
    {
        if (actor == partner || partner.IsDefeated || partner.Side != actor.Side || !Has(actor, 2, 2)
            || Effect(partner, AllyProtection)?.FirstStackSourceId != actor.Id.Value) return;
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(LinkEffect, $"Lien mutuel : {partner.DisplayName}",
            StatusEffectKind.StatModifier, battle.StatusClockFor(actor.Id.Value), LinkTurns * CombatTime.TicksPerTurn + 1,
            magnitude: 0, sourceCombatantId: partner.Id.Value, sourceActionName: skill.DisplayName));
    }

    public static void ApplyAlteration(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill)
    {
        if (target.IsDefeated || target.Side == actor.Side || !Has(actor, 2, 4)) return;
        target.RemoveStatusEffect(Altered);
        target.RemoveStatusEffect(AlteredNeutral);
        var register = EmotionalTypeCode.ParseRequired(skill.EmotionalRegister, "Altération");
        ManeTalents.ApplyStatus(battle, target, actor, skill, Has(actor, 2, 5) ? AlteredNeutral : Altered,
            "Altération", StatusEffectKind.StatModifier, (int)register, AlterationTurns);
    }

    public static EmotionalType? AlteredType(Combatant actor) =>
        (Effect(actor, AlteredNeutral) ?? Effect(actor, Altered)) is { } effect
            ? (EmotionalType)effect.Magnitude : null;
    public static bool HasNeutralTechniques(Combatant actor) => Effect(actor, AlteredNeutral) is not null;
    public static EmotionalType EffectiveNaturalType(Combatant actor) => AlteredType(actor) ?? actor.NaturalEmotionalType;

    public static IEnumerable<string> SelectableRegisters => Enum.GetNames<EmotionalType>()
        .Select(name => name.ToLowerInvariant());

    public static DamageEffectiveness? OverrideEffectiveness(Combatant actor, Combatant target, CombatantSkill skill,
        CombatantTypeProfile defender, EmotionalAffinityMatrixSnapshot matrix, EmotionalType attackType)
    {
        var original = defender.EffectivenessAgainst(attackType);
        if (original == DamageEffectiveness.Immune) return null;
        if (skill.Key == SupportStrike && skill.Tags.Contains("thomas.force-weak"))
            return DamageEffectiveness.Weak;
        if (Effect(target, Analyzed) is { } mark && mark.FirstStackSourceId == actor.Id.Value
            && HasAnalysisEffect(mark.Magnitude, 1))
            return DamageEffectiveness.Weak;
        if (original == DamageEffectiveness.Weak && Effect(actor, Analyzed) is { } counter
            && counter.FirstStackSourceId == target.Id.Value && HasAnalysisEffect(counter.Magnitude, 3)
            && matrix.Resolve(actor.NaturalEmotionalType, target.NaturalEmotionalType) == DamageEffectiveness.Weak)
            return DamageEffectiveness.Neutral;
        return null;
    }

    public static decimal DirectMultiplier(Combatant actor, Combatant target, DamageEffectiveness outcome) =>
        (actor.Side == CombatantSide.Player && target.Side == CombatantSide.Enemy && Effect(target, Analyzed) is { } mark
            && GrantsSharedWeakness(mark.Magnitude)
            ? 1.05m : 1m)
        * (outcome is DamageEffectiveness.Neutral or DamageEffectiveness.Weak && Effect(target, AllyProtection) is not null
            ? .85m : 1m);

    public static string? Description(CombatantSkill skill) => skill.Key switch
    {
        Analyst => "Inflige de légers dégâts magiques de Mémoire et révèle la fiche d’un ennemi pour ce combat."
            + (skill.Tags.Contains(Node(2, 1)) ? " Sur un autre allié, réduit de 15 % les dégâts directs neutres et super efficaces qu’il subit pendant 4 de ses tours." : ""),
        Erudition => "Analyse tous les ennemis du rang visé sans infliger de dégâts.",
        Link => "Lie Thomas à un allié déjà analysé pendant 4 tours de Thomas. Après un coup direct qui touche une cible, l’autre peut frapper la même cible si elle est encore en vie."
            + (skill.Tags.Contains(Node(2, 3)) ? " L’attaque de soutien de l’allié est super efficace, hors immunité." : ""),
        Alteration => "Change l’affinité de la cible au registre choisi pendant 3 de ses tours."
            + (skill.Tags.Contains(Node(2, 5)) ? " Toutes ses techniques passent au type neutre." : " Les techniques sans type propre suivent son nouveau registre."),
        SupportStrike => "Attaque physique de soutien déclenchée par le Lien mutuel.",
        _ => null
    };
}
