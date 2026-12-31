using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Domain.Combats.Typing;

/// <summary>Active element vocabulary and authored species affinities, independent of physical/magical category.
/// Legacy emotional ordinals remain readable for archived snapshots only.</summary>
public static class ElementalCombatRules
{
    public const string Version = "elemental-affinity-2.0.0";
    public static readonly IReadOnlyList<EmotionalType> ActiveTypes = Array.AsReadOnly(new[]
    {
        EmotionalType.Neutral, EmotionalType.Fire, EmotionalType.Water, EmotionalType.Ice,
        EmotionalType.Lightning, EmotionalType.Earth, EmotionalType.Wind, EmotionalType.Light, EmotionalType.Darkness
    });
    public static readonly IReadOnlyList<EmotionalType> LegacyTypes = Array.AsReadOnly(
        Enum.GetValues<EmotionalType>().Where(t => (int)t <= 7).ToArray());
    public static bool IsElemental(EmotionalAffinityMatrixSnapshot snapshot) => snapshot.Version == Version;
    public static bool IsActive(EmotionalType type) => ActiveTypes.Contains(type);
    public static EmotionalAffinityMatrixSnapshot Matrix { get; } = EmotionalAffinityMatrixSnapshot.Create(
        Version, from attack in ActiveTypes from defense in ActiveTypes
        select new EmotionalAffinityRuleSnapshot(attack, defense, DamageEffectiveness.Neutral, 1));

    // There is deliberately no elemental rock-paper-scissors cycle. The natural
    // element is a descriptive identity; the species is the defensive contract.
    private sealed record Species(EmotionalType Identity, EmotionalType[] Weak, EmotionalType[] Resistant);
    private static readonly IReadOnlyDictionary<string,Species> Bestiary = new Dictionary<string,Species>(StringComparer.Ordinal)
    {
        ["intro.wolf"] = new(EmotionalType.Neutral, [EmotionalType.Fire], []),
        [AnnexEnemySkills.Porcelain] = new(EmotionalType.Earth, [EmotionalType.Lightning], [EmotionalType.Earth]),
        [AnnexEnemySkills.Mue] = new(EmotionalType.Neutral, [EmotionalType.Fire], [EmotionalType.Wind]),
        [AnnexEnemySkills.Lithophage] = new(EmotionalType.Earth, [EmotionalType.Water,EmotionalType.Ice], [EmotionalType.Earth]),
        [GhostEnemySkills.Ghost] = new(EmotionalType.Darkness, [EmotionalType.Light], [EmotionalType.Darkness]),
        [GhostEnemySkills.Soldier] = new(EmotionalType.Darkness, [EmotionalType.Light], [EmotionalType.Darkness]),
        [PrologueEnemySkills.WatcherKey] = new(EmotionalType.Darkness, [EmotionalType.Light], [EmotionalType.Darkness]),
        [PrologueEnemySkills.ParticleKey] = new(EmotionalType.Light, [EmotionalType.Lightning], [EmotionalType.Light]),
        [PrologueEnemySkills.SalamanderKey] = new(EmotionalType.Fire, [EmotionalType.Water,EmotionalType.Ice], [EmotionalType.Fire]),
        [MarshHunter.Key] = new(EmotionalType.Water, [EmotionalType.Lightning,EmotionalType.Ice], [EmotionalType.Water]),
        // The Eye is an unexplained entity, not an ordinary element-bound creature.
        [MinaDreamEye.Key] = new(EmotionalType.Darkness, [], [])
    };

    public static EmotionalType Identity(Combatant actor) =>
        Bestiary.TryGetValue(actor.SourceDefinitionKey, out var species) ? species.Identity
        : IsActive(actor.NaturalEmotionalType) ? actor.NaturalEmotionalType : EmotionalType.Neutral;

    public static BaseEmotionalAffinity Incoming(Combatant actor, EmotionalType incoming)
    {
        if (actor.Side == CombatantSide.Enemy && Bestiary.TryGetValue(actor.SourceDefinitionKey, out var species))
        {
            if (species.Weak.Contains(incoming)) return new(DamageEffectiveness.Weak, 1.5);
            if (species.Resistant.Contains(incoming)) return new(DamageEffectiveness.Resistant, .75);
        }
        return new(DamageEffectiveness.Neutral, 1);
    }

    public static CombatantTypeProfile Profile(Combatant combatant)
    {
        var modifiers = combatant.EmotionalAffinityModifiers.Where(m => IsActive(m.IncomingRegister)
            && m.IncomingRegister != EmotionalType.Neutral).ToList();
        if (ThomasTalents.AlteredType(combatant) is { } altered && IsActive(altered) && altered != EmotionalType.Neutral)
            modifiers.Add(EmotionalAffinityModifier.Create(ThomasTalents.AlteredNeutral, altered,
                DamageEffectiveness.Weak, priority: 100));
        return new CombatantTypeProfile(EmotionalType.Neutral,
            ActiveTypes.ToDictionary(t=>t,t=>Incoming(combatant,t)),modifiers,elemental:true);
    }

    public static decimal PeriodicMultiplier(Combatant target,string key)
    {
        var element=CampaignStatusElements.Element(key);
        if(element==EmotionalType.Neutral)return 1m;
        var profile=Profile(target);
        return (decimal)profile.BaseMultiplierAgainst(element)*Math.Max(.05m,1m+profile.MultiplierPercentAgainst(element)/100m);
    }

    // Migrate old technique declarations by the actual authored action, never by
    // an emotional enum ordinal (Mélancolie is not intrinsically Fire).
    public static EmotionalType SkillElement(CombatantSkill skill)
    {
        var type = EmotionalTypeCode.ParseRequired(skill.EmotionalRegister, $"Skill '{skill.Key}' element");
        if (type != EmotionalType.Neutral && IsActive(type)) return type;
        if (skill.Key == PorteurInnate.Key || skill.Key == PrologueEnemySkills.FlameBreath) return EmotionalType.Fire;
        if (skill.Key is AnnexEnemySkills.Shard or AnnexEnemySkills.Stones or AnnexEnemySkills.Emerge)
            return EmotionalType.Earth;
        if (skill.Key is ManeTalents.Compassion or ManeTalents.Pity or ManeTalents.Judgement)
            return EmotionalType.Light;
        if (skill.Key == MinaDreamEye.GazeKey) return EmotionalType.Darkness;
        if (skill.Key == ThomasTalents.Alteration) return EmotionalType.Neutral;
        return IsActive(type) ? type : EmotionalType.Neutral;
    }

    public static EmotionalType AttackElement(Combatant actor, CombatantSkill skill) =>
        TacticalBasicAttack.Is(skill) || ThomasTalents.HasNeutralTechniques(actor)
            ? EmotionalType.Neutral : SkillElement(skill);

    public static double Multiplier(DamageEffectiveness outcome) => outcome switch
    {
        DamageEffectiveness.Weak => 1.5, DamageEffectiveness.Resistant or DamageEffectiveness.Immune => .75, _ => 1
    };

    public static DamageEffectiveness WithoutImmunity(DamageEffectiveness outcome) =>
        outcome == DamageEffectiveness.Immune ? DamageEffectiveness.Resistant : outcome;
}
