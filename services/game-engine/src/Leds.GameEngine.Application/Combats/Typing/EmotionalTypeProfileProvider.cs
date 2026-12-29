using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Typing;

/// <summary>
/// Derives every defensive affinity from the combatant's snapshotted natural register.
/// Character keys and tactical archetypes never participate in affinity resolution.
/// </summary>
public sealed class EmotionalTypeProfileProvider : ICombatantTypeProfileProvider
{
    public CombatantTypeProfile Resolve(
        Combatant combatant,
        EmotionalAffinityMatrixSnapshot emotionalAffinityMatrix)
    {
        ArgumentNullException.ThrowIfNull(combatant);
        ArgumentNullException.ThrowIfNull(emotionalAffinityMatrix);

        if (ElementalCombatRules.IsElemental(emotionalAffinityMatrix))
        {
            var modifiers = combatant.EmotionalAffinityModifiers.Where(m => ElementalCombatRules.IsActive(m.IncomingRegister)
                && m.IncomingRegister != EmotionalType.Neutral).ToList();
            // The chosen element is an additional temporary weakness; the
            // species' natural identity and its other affinities do not change.
            if (ThomasTalents.AlteredType(combatant) is { } altered && ElementalCombatRules.IsActive(altered)
                && altered != EmotionalType.Neutral)
                modifiers.Add(EmotionalAffinityModifier.Create(ThomasTalents.AlteredNeutral, altered,
                    DamageEffectiveness.Weak, priority: 100));
            return new CombatantTypeProfile(EmotionalType.Neutral,
                ElementalCombatRules.ActiveTypes.ToDictionary(t => t, t => ElementalCombatRules.Incoming(combatant,t)),
                modifiers, elemental: true);
        }

        var baseProfile = Profile(
            ThomasTalents.EffectiveNaturalType(combatant),
            emotionalAffinityMatrix,
            combatant.EmotionalAffinityModifiers);

        // An item-driven attack type override changes the offensive type only;
        // the combatant keeps its innate weaknesses / resistances / immunities.
        var effectiveAttack = ThomasTalents.HasNeutralTechniques(combatant) ? EmotionalType.Neutral
            : ThomasTalents.AlteredType(combatant) ?? combatant.AttackTypeOverride ?? baseProfile.AttackType;
        if (effectiveAttack != baseProfile.AttackType)
        {
            return new CombatantTypeProfile(
                effectiveAttack,
                baseProfile.BaseAffinities,
                combatant.EmotionalAffinityModifiers);
        }

        return baseProfile;
    }

    public EmotionalType ResolveAttackType(Combatant attacker, CombatantSkill skill)
    {
        if (ThomasTalents.HasNeutralTechniques(attacker)) return EmotionalType.Neutral;
        if (TryResolveIntrinsicType(skill, out var intrinsic))
        {
            return intrinsic;
        }

        // Default / basic attacks follow the caster's character/archetype type
        // (and can be modified by items).
        return ThomasTalents.AlteredType(attacker) ?? attacker.AttackTypeOverride ?? attacker.NaturalEmotionalType;
    }

    /// <summary>
    /// Resolves a skill's own emotional identity exclusively from the Catalog
    /// <c>EmotionalRegister</c> contract, independently
    /// of any caster. Used both by <see cref="ResolveAttackType"/> (which then falls back to
    /// the caster's type) and by <see cref="Dtos.CombatantSkillRuntimeDto.FromDomain"/> to
    /// surface a skill's "élément" badge in the UI for true spells (basic attacks correctly
    /// return false because Catalog explicitly declares them <c>Neutral</c>).
    /// </summary>
    public static bool TryResolveIntrinsicType(CombatantSkill? skill, out EmotionalType type)
    {
        var registerType = EmotionalTypeCode.ParseRequired(
            skill?.EmotionalRegister,
            $"Skill '{skill?.Key ?? "<unknown>"}' EmotionalRegister");

        if (registerType != EmotionalType.Neutral)
        {
            type = registerType;
            return true;
        }

        type = default;
        return false;
    }

    private static CombatantTypeProfile Profile(
        EmotionalType naturalRegister,
        EmotionalAffinityMatrixSnapshot emotionalAffinityMatrix,
        IReadOnlyCollection<EmotionalAffinityModifier> modifiers)
    {
        return new CombatantTypeProfile(
            naturalRegister,
            ResolveAffinities(),
            modifiers);

        IReadOnlyDictionary<EmotionalType, BaseEmotionalAffinity> ResolveAffinities() =>
            ElementalCombatRules.LegacyTypes.ToDictionary(
                attack => attack,
                attack => new BaseEmotionalAffinity(
                    emotionalAffinityMatrix.Resolve(attack, naturalRegister),
                    emotionalAffinityMatrix.ResolveMultiplier(attack, naturalRegister)));
    }
}
