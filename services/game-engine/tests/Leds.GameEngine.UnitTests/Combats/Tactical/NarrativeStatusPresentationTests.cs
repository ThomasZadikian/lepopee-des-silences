using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

/// <summary>Wire contracts for effect descriptions used by both the battle dossier and the replay.</summary>
public sealed class NarrativeStatusPresentationTests
{
    [Theory]
    [InlineData(CombatArts.VeilStatus, "Buff")]
    [InlineData("prologue.veilleur.disparition", "Buff")]
    [InlineData(Combatant.PriestessBlessingKey, "Buff")]
    [InlineData(TacticalCombat.HeroicAnchorEffect, "Buff")]
    [InlineData(TacticalCombat.LastOathArmedEffectKey, "Buff")]
    [InlineData(TacticalCombat.CounterGuardResolveEffectKey, "Buff")]
    [InlineData(TacticalCombat.CounterGuardElanEffectKey, "Buff")]
    [InlineData(ManeTalents.LoveGuard, "Buff")]
    [InlineData(ManeTalents.VengeanceArmed, "Buff")]
    [InlineData(ManeTalents.Soothing, "Buff")]
    [InlineData(MinaCombatKit.DiamondImmobile, "Debuff")]
    [InlineData(MinaCombatKit.DiamondDrift, "Debuff")]
    [InlineData(ThomasTalents.AlertDebuff, "Debuff")]
    [InlineData(ThomasTalents.Analyzed, "Debuff")]
    [InlineData(ThomasTalents.AllyProtection, "Buff")]
    [InlineData(ThomasTalents.LinkEffect, "Buff")]
    [InlineData(ThomasTalents.Altered, "Debuff")]
    [InlineData(ThomasTalents.AlteredNeutral, "Debuff")]
    [InlineData(MinaCombatKit.WorldStop, "Buff")]
    [InlineData(MinaCombatKit.GoldGuard, "Buff")]
    [InlineData(MinaCombatKit.MiniatureMark, "Debuff")]
    [InlineData(MinaCombatKit.WorldWeakness, "Debuff")]
    [InlineData(MinaCombatKit.WorldExposure, "Debuff")]
    [InlineData(MinaCombatKit.DiamondExposure, "Debuff")]
    [InlineData(TacticalCombat.WatcherMark, "Debuff")]
    [InlineData(TacticalCombat.WatcherSentence, "Debuff")]
    [InlineData(TacticalCombat.WatcherMarkedBySight, "Debuff")]
    [InlineData(TacticalCombat.WatcherSacrifice, "Debuff")]
    [InlineData(TacticalCombat.WatcherGrace, "Buff")]
    [InlineData("hall.butler.inspired", "Buff")]
    [InlineData("hall.butler.loss", "Debuff")]
    [InlineData("hall.butler.tea-exposure", "Debuff")]
    [InlineData(TacticalCombat.WatcherFury, "Buff")]
    [InlineData(TacticalCombat.TrainingBossRally, "Buff")]
    [InlineData(TacticalCombat.WatcherProtected, "Buff")]
    [InlineData(TacticalCombat.WatcherMirror, "Buff")]
    [InlineData(TacticalCombat.TrainingBossAura, "Buff")]
    [InlineData(TacticalCombat.TrainingBossTerror, "Debuff")]
    [InlineData(TacticalCombat.TrainingBossWeakness, "Debuff")]
    [InlineData(TacticalCombat.PlateauAngleKey, "Buff")]
    [InlineData("hall.sentinel.sommation.pressure", "Debuff")]
    [InlineData("hall.sentinel.verdict.discount", "Buff")]
    public void AuthoredEffectsPublishTheirOwnPolarityAndMeaning(string key, string polarity)
    {
        var dto = Project(key);
        dto.Polarity.Should().Be(polarity);
        (dto.Modifiers?.Count > 0 || !string.IsNullOrWhiteSpace(dto.Detail)).Should().BeTrue();
    }

    [Fact]
    public void IdenticalWorldStopKeyDescribesDifferentEffectDependingOnItsControlKind()
    {
        var stun = Project(MinaCombatKit.WorldStop, StatusEffectKind.Stun);
        stun.Polarity.Should().Be("Debuff");
        stun.Detail.Should().Contain("Passe son prochain tour");
        Project(MinaCombatKit.WorldStop).Detail.Should().Contain("Rémanence");
        var collective = Project(TacticalCombat.CollectiveRearProtectionKey, stat: CombatStat.Defense);
        collective.Detail.Should().Contain("Ne se cumule pas");
        collective.Modifiers.Should().ContainSingle();
    }

    [Theory]
    [InlineData(CombatStat.Evasion, 5, "Esquive", "PercentagePoints", 5, "Buff")]
    [InlineData(CombatStat.CriticalChanceBonus, 5, "Chances de critique", "PercentagePoints", 5, "Buff")]
    [InlineData(CombatStat.MagicDamageBonus, 5, "Dégâts magiques infligés", "Percent", 5, "Buff")]
    [InlineData(CombatStat.PhysicalDamageBonus, 5, "Dégâts physiques infligés", "Percent", 5, "Buff")]
    [InlineData(CombatStat.FireDamageBonus, 5, "Dégâts de feu infligés", "Percent", 5, "Buff")]
    [InlineData(CombatStat.DotDamageBonus, -5, "Dégâts sur la durée infligés", "Percent", -5, "Debuff")]
    [InlineData(CombatStat.HealingBonus, 5, "Soins prodigués", "Percent", 5, "Buff")]
    [InlineData(CombatStat.PhysicalDamageTakenPercent, 5, "Dégâts physiques subis", "Percent", 5, "Debuff")]
    [InlineData(CombatStat.MagicDamageReduction, 5, "Dégâts magiques subis", "Percent", -5, "Buff")]
    [InlineData(CombatStat.IncomingDamageReductionPercent, 5, "Dégâts subis", "Percent", -5, "Buff")]
    [InlineData(CombatStat.SkillCostReductionPercent, -5, "Coût en mana et en charge", "Percent", -5, "Buff")]
    [InlineData(CombatStat.FlatManaCostBonus, 5, "Coût en mana", "Flat", 5, "Debuff")]
    [InlineData(CombatStat.AttackPower, 5, "Attaque physique de base", "Flat", 5, "Buff")]
    [InlineData(CombatStat.Defense, -5, "Défense physique de base", "Flat", -5, "Debuff")]
    [InlineData(CombatStat.Speed, 5, "Vitesse de base", "Flat", 5, "Buff")]
    [InlineData(CombatStat.Movement, 5, "Mouvement de base", "Flat", 5, "Buff")]
    [InlineData(CombatStat.Focus, 5, "Focus", "Flat", 5, "Buff")]
    [InlineData(CombatStat.MagicAttack, 5, "Attaque magique de base", "Flat", 5, "Buff")]
    [InlineData(CombatStat.MagicDefense, 5, "Défense magique de base", "Flat", 5, "Buff")]
    public void StatModifiersUseTheCorrectUnitsAndBeneficialSign(CombatStat stat, int magnitude, string label,
        string unit, int signedValue, string polarity)
    {
        var dto = Project("test.stat", stat: stat, magnitude: magnitude);
        var mod = dto.Modifiers.Should().ContainSingle().Which;
        mod.Label.Should().Be(label);
        mod.Unit.Should().Be(unit);
        mod.Value.Should().Be(signedValue);
        dto.Polarity.Should().Be(polarity);
    }

    [Theory]
    [InlineData(StatusEffectKind.Stun, "Debuff")]
    [InlineData(StatusEffectKind.Silence, "Debuff")]
    [InlineData(StatusEffectKind.Blind, "Debuff")]
    [InlineData(StatusEffectKind.GuardOverTime, "Buff")]
    [InlineData(StatusEffectKind.SkillGrant, "Buff")]
    public void GenericControlAndGrantEffectsAreNotPresentedAsNumericStats(StatusEffectKind kind, string polarity)
    {
        var dto = Project("test.generic", kind);
        dto.Polarity.Should().Be(polarity);
        dto.Detail.Should().NotBeNullOrWhiteSpace();
        dto.Modifiers.Should().BeNull();
    }

    [Theory]
    [InlineData(EmotionalType.Deni, DamageEffectiveness.Immune, "Buff", "Déni")]
    [InlineData(EmotionalType.Melancolie, DamageEffectiveness.Resistant, "Buff", "Mélancolie")]
    [InlineData(EmotionalType.Memoire, DamageEffectiveness.Weak, "Debuff", "Mémoire")]
    [InlineData(EmotionalType.Neutral, DamageEffectiveness.Immune, "Buff", "Neutre")]
    [InlineData(EmotionalType.Effroi, DamageEffectiveness.Immune, "Buff", "Effroi")]
    [InlineData(null, DamageEffectiveness.Weak, "Debuff", "registre concerné")]
    public void AffinityOutcomesDescribeTheAffectedRegister(EmotionalType? register, DamageEffectiveness outcome,
        string polarity, string label)
    {
        var dto = Project("test.affinity", StatusEffectKind.AffinityModifier, register: register, outcome: outcome);
        dto.Detail.Should().Contain(label);
        dto.Polarity.Should().Be(polarity);
    }

    [Theory]
    [InlineData(-5, "Buff")]
    [InlineData(5, "Debuff")]
    public void ScalarAffinityEffectsUseSignedPercent(int magnitude, string polarity)
    {
        var dto = Project("test.affinity", StatusEffectKind.AffinityModifier, magnitude: magnitude, register: EmotionalType.Deni);
        dto.Polarity.Should().Be(polarity);
        dto.Modifiers.Should().ContainSingle().Which.Value.Should().Be(magnitude);
        Project("test.affinity", StatusEffectKind.AffinityModifier, magnitude: 0, register: EmotionalType.Deni).Detail
            .Should().Contain("Modifie");
    }

    [Theory]
    [InlineData(EmotionalType.Neutral, "Neutre")]
    [InlineData(EmotionalType.Deni, "Déni")]
    [InlineData(EmotionalType.Melancolie, "Mélancolie")]
    [InlineData(EmotionalType.Memoire, "Mémoire")]
    [InlineData(EmotionalType.Folie, "Folie")]
    public void AlterationPublishesDefensiveRegisterAndNeutralTechniques(EmotionalType type, string label)
    {
        Project(ThomasTalents.Altered, magnitude: (int)type).Detail.Should().Contain(label).And.NotContain("Techniques");
        Project(ThomasTalents.AlteredNeutral, magnitude: (int)type).Detail.Should().Contain(label).And.Contain("Techniques de type neutre");
    }

    [Fact]
    public void UnknownOrZeroStatDoesNotInventAModifier()
    {
        Project("test.zero", stat: CombatStat.AttackPower, magnitude: 0).Modifiers.Should().BeNull();
        Project("test.unknown", stat: (CombatStat)999).Modifiers.Should().BeNull();
    }

    private static CombatantStatusEffectDto Project(string key, StatusEffectKind kind = StatusEffectKind.StatModifier,
        CombatStat stat = CombatStat.None, int magnitude = 5, EmotionalType? register = null, DamageEffectiveness? outcome = null) =>
        CombatantStatusEffectDto.FromNonVitalitySnapshot(new NonVitalityStatusSnapshot(
            key, "Effet", kind, stat, magnitude, 1, false, 5, 0,
            CombatTime.TicksPerTurn, CombatTime.TicksPerTurn, 2 * CombatTime.TicksPerTurn, false, [], register, outcome));
}
