using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    // Use the public runtime contract, not the assembly-private resolver
    // helper: this is exactly the targeted forecast the native HUD receives.
    private static int TargetedCardAmount(TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant target) =>
        TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(u=>u.Combatant.Id==actor.Id.Value)
            .Combatant.Skills.Single(s=>s.Key==skill.Key).TargetPreviews!.Single(p=>p.TargetId==target.Id.Value).Amount;

    [Theory]
    [InlineData("Physical", 25)]
    [InlineData("Magic", 12)]
    public void SkillMagnitudeUsesRealEffectiveCasterStatsButNotRecipientDefense(string category,int attack)
    {
        var skill=CombatantSkill.Create("skill.card","Sort","Damage","SingleEnemy","Damage",
            0,0,11,category:category,emotionalRegister:"Neutral");
        var actor=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,80,0,0,100,0,[skill],attackPower:25,magicAttack:12,speed:30,focus:60,maxMana:100);
        var target=Combatant.CreateEnemy("plain","Cible","Bruiser",1000,defense:0,magicDefense:0,speed:1);
        var armored=Combatant.CreateEnemy("armored","Armure","Bruiser",1000,defense:90,magicDefense:80,speed:1);
        var battle=Make([(actor,SideBattleRank.Front)],[(target,SideBattleRank.Front),(armored,SideBattleRank.Front)]);
        var estimate=CombatSkillEffectResolver.PreviewMagnitude(battle,actor,skill);
        estimate.BasePower.Should().Be(11);
        estimate.EstimatedDamage.Should().Be(TacticalDamageFormula.CalculateBaseDamage(11,attack,0));
        estimate.EstimatedDamage.Should().Be(TargetedCardAmount(battle,actor,skill,target));
        TargetedCardAmount(battle,actor,skill,armored).Should().BeLessThan(estimate.EstimatedDamage!.Value);
        TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single().Combatant.Skills.Single().Magnitude.Should().Be(estimate);
        // A caster-side attack stat modifier must change the card, but a
        // recipient status should affect only the targeted forecast.
        actor.ApplyStatusEffect(CombatStatusEffect.Create("card.bonus","Bonus",StatusEffectKind.StatModifier,0,0,50,
            stat:category=="Magic"?CombatStat.MagicAttack:CombatStat.AttackPower,isMagnitudePercentOfBaseStat:true,isPermanent:true));
        var after=CombatSkillEffectResolver.PreviewMagnitude(battle,actor,skill);
        after.EstimatedDamage.Should().BeGreaterThan(estimate.EstimatedDamage.Value);
        after.EstimatedDamage.Should().Be(TargetedCardAmount(battle,actor,skill,target));
        actor.Mana.Should().Be(100);actor.CurrentVitality.Should().Be(80);
    }

    [Fact]
    public void SkillMagnitudeRespectsInnateTalentMultiplierAndSeparatesHealthDependentHealing()
    {
        var skills=ManeTalents.LegacySkills([ManeTalents.Node(2,1),ManeTalents.Node(2,2),ManeTalents.Node(2,3)]);
        var actor=Combatant.Create(CombatantId.New(),"mane","Hizumi",CombatantSide.Player,"Caster",
            150,80,0,0,100,0,skills,magicAttack:20,speed:30,maxMana:100);
        var enemy=Combatant.CreateEnemy("plain","Cible","Guard",1000,magicDefense:0,speed:1);
        var battle=Make([(actor,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        var skill=skills.Single(x=>x.Key==ManeTalents.Compassion);
        var e=CombatSkillEffectResolver.PreviewMagnitude(battle,actor,skill);
        e.BasePower.Should().Be(skill.BasePower);
        e.EstimatedDamage.Should().Be(TargetedCardAmount(battle,actor,skill,enemy));
        e.EstimatedHealingPercent.Should().Be(ManeTalents.CompassionHealingPercent(skill));
        e.EstimatedHealing.Should().BeNull();
        var support=CombatantSkill.Create("card.guard","Protection","Guard","Self","Guard",0,0,0,emotionalRegister:"Neutral");
        CombatSkillEffectResolver.PreviewMagnitude(battle,actor,support).EstimatedDamage.Should().BeNull();
    }

    [Fact]
    public void SkillDescriptionKeepsSecondaryNumbersAndDropsOnlyDirectPotency()
    {
        BattleSkillDescriptions.WithoutBasePower("Inflige 8 points de dégâts physiques (puissance 8). Inflige 8 dégâts magiques par tour pendant 5 tours et soigne de 15 %.",8)
            .Should().Be("Inflige des dégâts physiques. Inflige 8 dégâts magiques par tour pendant 5 tours et soigne de 15 %.");
        BattleSkillDescriptions.WithoutBasePower("Frappe de mêlée de puissance 20. Retire 6 points de garde.")
            .Should().Be("Frappe de mêlée. Retire 6 points de garde.");
        ThomasTalents.AnalystDescription.Should().NotContain("puissance").And.NotContain("Une fiche connue");
        ThomasTalents.AnalystDescription.Should().Contain("doublés").And.Contain("déjà été analysée");
    }
}
