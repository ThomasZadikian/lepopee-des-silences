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
    public const string Alert = "skill.thomas.tactical-alert";
    public const string Synthesis = "skill.thomas.synthesis";
    public const string Final = "thomas.final";
    public const string AlertDebuff = "thomas.alert.weakened";
    public const string Tempo = "thomas.tempo";
    public const string AnalystDescription = "Inflige des dégâts magiques neutres (puissance 11) et révèle la fiche d’un ennemi pour ce combat. Les dégâts sont doublés si cette unité a déjà été analysée dans le combat. Une fiche connue d’une autre traversée ne suffit pas.";
    public const string AlertDescription = "Donne 6 points de garde aux alliés vivants. Les ennemis déjà analysés infligent 10 % de dégâts directs en moins jusqu’à la fin de leur prochain tour. Coût : 16 mana. Recharge : 3 tours.";
    public const string SynthesisDescription = "Analyse tous les ennemis vivants. Inflige des dégâts magiques neutres (puissance 20) à ceux qui étaient déjà analysés avant le lancer. Coût : 24 mana. Recharge : 4 tours.";
    public const int AnalystPower = 11;
    public const int AnalysisProtectionTurns = 4;
    public const int LinkTurns = 4;
    public const int AlterationTurns = 3;

    public static string Node(int branch, int rank) => FormattableString.Invariant($"thomas.branch-{branch}.{rank}");
    public static bool IsSkill(string key) => key is Analyst or Erudition or Link or Alteration or SupportStrike or Alert or Synthesis;
    public static bool Has(Combatant actor, int branch, int rank) => actor.PermanentSkills.Any(
        skill => skill.Key == Analyst && skill.Tags.Contains(Node(branch, rank)));
    public static bool IsThomas(Combatant actor) => actor.Side == CombatantSide.Player
        && actor.PermanentSkills.Any(skill => skill.Key == Analyst);

    private static readonly HashSet<string> KnownTalentKeys = Enumerable.Range(1, 3)
        .SelectMany(family => Enumerable.Range(1, 5).Select(id => Node(family, id)))
        .ToHashSet(StringComparer.Ordinal);

    public static IReadOnlyCollection<CombatantSkill> Skills(IReadOnlyCollection<string> talentKeys)
    {
        var tags = ClassicalTalentLoadout.Read(talentKeys, KnownTalentKeys);
        List<CombatantSkill> result = [Create(Analyst, "Analyste", "Damage",
            tags.Contains(Node(2, 1)) ? "AllyOrEnemy" : "SingleEnemy", "ThomasAnalyst", 8, AnalystPower, tags)];
        var reachedTechnique = tags.Length == ClassicalTalentLoadout.FinalRequiredPoints;
        var erudition = reachedTechnique && tags.Contains(Node(1, 4));
        if (erudition)
            result.Add(Create(Erudition, "Érudition", "Support", "SingleEnemy", "ThomasErudition", 14, 0,
                tags, cooldown: 2, area: TacticalAreaShape.Cross));
        if (tags.Contains(Node(2, 1)) && tags.Contains(Node(2, 2)))
            result.Add(Create(Link, "Lien mutuel", "Buff", "SingleAlly", "ThomasLink", 14, 0, tags, cooldown: 3));
        if (reachedTechnique && !erudition && tags.Contains(Node(2, 4)))
            result.Add(Create(Alteration, "Altération", "Debuff", "SingleEnemy", "ThomasAlteration", 18, 0, tags, cooldown: 3));
        if (reachedTechnique)
        {
            if (!erudition && !tags.Contains(Node(2, 4)) && tags.Contains(Node(3, 5)))
                result.Add(Create(Alert, "Alerte tactique", "Buff", "Self", "ThomasAlert", 16, 0, tags, cooldown: 3));
            if (talentKeys.Contains(Final))
                result.Add(Create(Synthesis, "Synthèse tactique", "Damage", "Self", "ThomasSynthesis", 24, 20, tags,
                    cooldown: 4, area: TacticalAreaShape.Map));
        }
        return result;
    }

    private static CombatantSkill Create(string key, string name, string kind, string target, string effect, int mana,
        int power, string[] tags, int cooldown = 0, TacticalAreaShape area = TacticalAreaShape.Single) =>
        CombatantSkill.Create(key, name, kind, target, effect, mana, 0, power, tags: tags, category: "Magic",
            tacticalAreaShape: area, cooldown: cooldown, emotionalRegister: "Memoire");

    public static CombatantSkill AnalystDamage(CombatantSkill original) => Create(
        Analyst, original.DisplayName, "Damage", "SingleEnemy", "Damage",
        original.ManaCost, original.BasePower, [.. original.Tags]);

    public static CombatantSkill SynthesisDamage(CombatantSkill original) => Create(
        Synthesis, original.DisplayName, "Damage", "AllEnemies", "Damage",
        original.ManaCost, original.BasePower, [.. original.Tags], area: TacticalAreaShape.Map);

    public static decimal OutgoingMultiplier(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill)
    {
        var alert = Effect(actor, AlertDebuff) is null ? 1m : .90m;
        if (skill.Key != Analyst || target.Side == actor.Side) return alert;
        var repeat = Effect(target, Analyzed) is null ? 1m : 2m;
        var middle = Has(actor, 3, 3) && battle.RankOf(actor) == SideBattleRank.Middle ? 1.15m : 1m;
        return alert * repeat * middle;
    }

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

    public static void MarkAnalyzed(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill) =>
        MarkAnalyzed(battle,actor,target,skill.DisplayName);

    // Scripted reveals use the same analysis state, without pretending a technique was cast.
    public static void MarkAnalyzed(TacticalCombat battle, Combatant actor, Combatant target, string sourceActionName)
    {
        var effects = MixedAnalysisMask;
        for (var rank = 1; rank <= 3; rank++)
            if (Has(actor, 1, rank))
                effects |= 1 << (rank - 1);
        target.ReplaceStatusEffect(CombatStatusEffect.Create(Analyzed, "Analysé", StatusEffectKind.StatModifier,
            battle.StatusClockFor(target.Id.Value), durationTicks: 1, magnitude: effects, isPermanent: true,
            sourceCombatantId: actor.Id.Value, sourceActionName: sourceActionName, sourceCasterName: actor.DisplayName));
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
        ManeTalents.ApplyStatus(battle, target, actor, skill, AlteredNeutral,
            "Altération", StatusEffectKind.StatModifier, (int)register, AlterationTurns);
    }

    public static EmotionalType? AlteredType(Combatant actor) =>
        (Effect(actor, AlteredNeutral) ?? Effect(actor, Altered)) is { } effect
            ? (EmotionalType)effect.Magnitude : null;
    public static bool HasNeutralTechniques(Combatant actor) => Effect(actor, AlteredNeutral) is not null;
    public static EmotionalType EffectiveNaturalType(Combatant actor) => AlteredType(actor) ?? actor.NaturalEmotionalType;

    public static IEnumerable<string> SelectableRegisters => ElementalCombatRules.LegacyTypes.Select(type=>type.ToString().ToLowerInvariant());

    public static IEnumerable<string> SelectableElements(EmotionalAffinityMatrixSnapshot matrix) =>
        ElementalCombatRules.IsElemental(matrix)
            ? ElementalCombatRules.ActiveTypes.Where(t=>t!=EmotionalType.Neutral).Select(t=>t.ToString().ToLowerInvariant())
            : SelectableRegisters;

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
            && (ElementalCombatRules.IsElemental(matrix)
                ? ElementalCombatRules.Incoming(target,attackType).Outcome == DamageEffectiveness.Weak
                : matrix.Resolve(actor.NaturalEmotionalType, target.NaturalEmotionalType) == DamageEffectiveness.Weak))
            return DamageEffectiveness.Neutral;
        return null;
    }

    public static decimal NeutralTacticalBonus(Combatant actor,Combatant target, CombatantSkill skill,
        EmotionalAffinityMatrixSnapshot matrix, EmotionalType attackType) =>
        ElementalCombatRules.IsElemental(matrix) && attackType==EmotionalType.Neutral &&
        (skill.Key==SupportStrike && skill.Tags.Contains("thomas.force-weak")
         || Effect(target,Analyzed) is { } mark && mark.FirstStackSourceId==actor.Id.Value && HasAnalysisEffect(mark.Magnitude,1))
        ? 1.5m : 1m;

    public static decimal DirectMultiplier(Combatant actor, Combatant target, DamageEffectiveness outcome) =>
        (actor.Side == CombatantSide.Player && target.Side == CombatantSide.Enemy && Effect(target, Analyzed) is { } mark
            && GrantsSharedWeakness(mark.Magnitude)
            ? 1.05m : 1m)
        * (outcome is DamageEffectiveness.Neutral or DamageEffectiveness.Weak && Effect(target, AllyProtection) is not null
            ? .85m : 1m);

    public static string? Description(CombatantSkill skill) => skill.Key switch
    {
        Analyst => AnalystDescription
            + (skill.Tags.Contains(Node(2, 1)) ? " Sur un autre allié, réduit de 15 % les dégâts directs neutres et super efficaces qu’il subit pendant 4 de ses tours." : ""),
        Erudition => "Analyse tous les ennemis du rang visé sans infliger de dégâts.",
        Link => "Lie Thomas à un allié déjà analysé pendant 4 tours de Thomas. Après un coup direct qui touche une cible, l’autre peut frapper la même cible si elle est encore en vie."
            + (skill.Tags.Contains(Node(2, 3)) ? " L’attaque de soutien de l’allié inflige 50 % de dégâts supplémentaires." : ""),
        Alteration => "Ajoute une faiblesse à l’élément choisi et rend les techniques de la cible neutres pendant 3 de ses tours.",
        Alert => AlertDescription,
        Synthesis => SynthesisDescription,
        SupportStrike => "Attaque physique de soutien déclenchée par le Lien mutuel.",
        _ => null
    };
}
