using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.StatusEffects;

public sealed class PeriodicStackingRulesTests
{
    private const int Turn = CombatTime.TicksPerTurn;

    [Fact]
    public void PoisonStacksOverFiveTurnsAndThenStartsFresh()
    {
        var target = Combatant.CreateEnemy("target", "Cible", "Training", 1000);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 0));
        foreach (var (turn, stacks) in new[] { (1,1), (2,2), (3,3), (4,3), (5,3) })
        {
            var effect = target.StatusEffects.Single();
            effect.Stacks.Should().Be(stacks);
            effect.ExpiresAtTick.Should().Be(5 * Turn);
            effect.NextTickAtTick.Should().Be(turn * Turn);
            target.TickStatusEffects(turn * Turn).Single(t => !t.Expired).Amount.Should().Be(70 * stacks);
            if (turn < 3)
                target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, turn * Turn));
        }
        target.StatusEffects.Should().BeEmpty();
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 5 * Turn));
        target.StatusEffects.Single().Stacks.Should().Be(1);
        target.StatusEffects.Single().ExpiresAtTick.Should().Be(10 * Turn);
    }

    [Fact]
    public void HealingStacksWithIndependentApplicationMagnitudesAndKeepsItsClock()
    {
        var target = Combatant.CreateEnemy("heal", "Cible", "Training", 1000);
        target.ApplyVitalityDamage(700);
        CombatStatusEffect Hot(int clock, int magnitude) => CombatStatusEffect.Create(
            "test.hot", "Soins", StatusEffectKind.HealOverTime, clock, 5 * Turn, magnitude,
            tickInterval: Turn, isMagnitudePercentOfMax: true);
        target.ApplyStatusEffect(Hot(0, 5));
        target.TickStatusEffects(Turn).Single().Amount.Should().Be(50);
        target.ApplyStatusEffect(Hot(Turn, 5));
        target.TickStatusEffects(2 * Turn).Single().Amount.Should().Be(100);
        target.ApplyStatusEffect(Hot(2 * Turn, 8));
        var reloaded = CombatPersistenceMapper.ToDomain(CombatPersistenceMapper.ToEntity(target, Guid.NewGuid()));
        var effect = reloaded.StatusEffects.Single();
        effect.ExpiresAtTick.Should().Be(5 * Turn);
        effect.NextTickAtTick.Should().Be(3 * Turn);
        effect.PeekPerTickAmount(1000).Should().Be(180);
        reloaded.TickStatusEffects(3 * Turn).Single().Amount.Should().Be(180);
        reloaded.DispelOneStatusStack(e => e.Key == "test.hot").Should().BeTrue();
        reloaded.StatusEffects.Single().PeekPerTickAmount(1000).Should().Be(100);
        reloaded.TickStatusEffects(5 * Turn);
        reloaded.StatusEffects.Should().BeEmpty();
    }

    [Fact]
    public void RepeatedPeriodicApplicationsAreNotSilentlyLostAtFiveStacks()
    {
        var target = Combatant.CreateEnemy("target", "Cible", "Training", 1000);
        for (int i = 0; i < 7; i++)
            target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 0));
        var reloaded = CombatPersistenceMapper.ToDomain(CombatPersistenceMapper.ToEntity(target, Guid.NewGuid()));
        reloaded.StatusEffects.Single().Stacks.Should().Be(7);
        reloaded.TickStatusEffects(Turn).Single().Amount.Should().Be(490);
    }

    [Fact]
    public void CurseDamageStacksButItsSpeedPenaltyDoesNot()
    {
        var target = Combatant.CreateEnemy("target", "Cible", "Training", 100, speed: 100);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Curse, 0));
        target.TickStatusEffects(Turn);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Curse, Turn));
        target.StatusEffects.Single().Stacks.Should().Be(2);
        target.EffectiveSpeed.Should().Be(90);
        target.TickStatusEffects(2 * Turn).Single().Amount.Should().Be(14);
    }

    [Fact]
    public void PercentagesAreAddedBeforeRoundingAndOtherStatusesStayIndependent()
    {
        var target = Combatant.CreateEnemy("target", "Cible", "Training", 95);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 0));
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 0));
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Curse, 0));
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Dazzled, 0));
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Dazzled, Turn));
        target.StatusEffects.Should().HaveCount(3);
        var poison = target.StatusEffects.Single(e => e.Key == CampaignStatusCatalog.PoisonKey);
        poison.PeekPerTickAmount(95).Should().Be(13);
        poison.TickAmountsByStack(Turn, 95).Should().Equal(7, 6);
        var dazzled = target.StatusEffects.Single(e => e.Key == CampaignStatusCatalog.DazzledKey);
        dazzled.Stacks.Should().Be(1);
        dazzled.ExpiresAtTick.Should().Be(4 * Turn + 1);
    }

    [Fact]
    public void FlatHealingRemaindersKeepTheirOwnPowerWithinTheOriginalExpiryAfterReload()
    {
        var target = Combatant.CreateEnemy("heal", "Cible", "Training", 100);
        target.ApplyVitalityDamage(80);
        CombatStatusEffect Hot(int clock, int magnitude, int remainder) => CombatStatusEffect.Create(
            "test.regen", "Régénération", StatusEffectKind.HealOverTime, clock, 5 * Turn,
            magnitude, tickInterval: Turn, extraFlatHealingTicks: remainder);
        target.ApplyStatusEffect(Hot(0, 2, 3));
        target.TickStatusEffects(Turn).Single().Amount.Should().Be(3);
        target.ApplyStatusEffect(Hot(Turn, 1, 1));
        var reloaded = CombatPersistenceMapper.ToDomain(CombatPersistenceMapper.ToEntity(target, Guid.NewGuid()));
        var effect = reloaded.StatusEffects.Single();
        effect.ExpiresAtTick.Should().Be(5 * Turn);
        reloaded.TickStatusEffects(2 * Turn).Single().Amount.Should().Be(5);
        reloaded.TickStatusEffects(3 * Turn).Single().Amount.Should().Be(4);
        reloaded.TickStatusEffects(4 * Turn).Single().Amount.Should().Be(3);
        reloaded.TickStatusEffects(5 * Turn).Single(t => !t.Expired).Amount.Should().Be(3);
        reloaded.StatusEffects.Should().BeEmpty();
    }
}
