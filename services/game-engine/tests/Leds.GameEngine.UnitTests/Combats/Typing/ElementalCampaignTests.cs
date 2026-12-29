using FluentAssertions;
using Leds.GameEngine.Application.Combats.Typing;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Typing;

public sealed class ElementalCampaignTests
{
    private readonly EmotionalTypeProfileProvider provider=new();

    [Theory]
    [InlineData("intro.wolf",EmotionalType.Fire,DamageEffectiveness.Weak)]
    [InlineData(AnnexEnemySkills.Porcelain,EmotionalType.Lightning,DamageEffectiveness.Weak)]
    [InlineData(AnnexEnemySkills.Mue,EmotionalType.Wind,DamageEffectiveness.Resistant)]
    [InlineData(AnnexEnemySkills.Lithophage,EmotionalType.Ice,DamageEffectiveness.Weak)]
    [InlineData(PrologueEnemySkills.WatcherKey,EmotionalType.Light,DamageEffectiveness.Weak)]
    [InlineData(PrologueEnemySkills.ParticleKey,EmotionalType.Light,DamageEffectiveness.Resistant)]
    [InlineData(PrologueEnemySkills.SalamanderKey,EmotionalType.Water,DamageEffectiveness.Weak)]
    [InlineData(PrologueEnemySkills.SalamanderKey,EmotionalType.Fire,DamageEffectiveness.Resistant)]
    [InlineData(MarshHunter.Key,EmotionalType.Lightning,DamageEffectiveness.Weak)]
    [InlineData(MinaDreamEye.Key,EmotionalType.Light,DamageEffectiveness.Neutral)]
    [InlineData("unknown",EmotionalType.Fire,DamageEffectiveness.Neutral)]
    public void Authored_species_profiles_are_sparse_and_never_immune(string key,EmotionalType element,DamageEffectiveness expected)
    {
        var enemy=Combatant.CreateEnemy(key,"Cible","Guard",100);
        var profile=provider.Resolve(enemy,ElementalCombatRules.Matrix);
        profile.EffectivenessAgainst(element).Should().Be(expected);
        profile.BaseMultiplierAgainst(element).Should().Be(ElementalCombatRules.Multiplier(expected));
        profile.BaseAffinities.Keys.Should().BeEquivalentTo(ElementalCombatRules.ActiveTypes);
        foreach(var type in ElementalCombatRules.ActiveTypes)
        {
            var outcome=DamageCalculator.Calculate(20,type,profile,1,0,critMultiplier:1.5);
            outcome.FinalAmount.Should().BeGreaterThan(0);
            outcome.IsCritical.Should().BeTrue();
            outcome.Effectiveness.Should().NotBe(DamageEffectiveness.Immune);
        }
        profile.BaseMultiplierAgainst(EmotionalType.Neutral).Should().Be(1);
    }

    [Fact]
    public void Permanent_old_immunity_modifier_becomes_resistance_and_neutral_stays_neutral()
    {
        var target=Combatant.CreateEnemy("intro.wolf","Loup","Guard",100);
        target.ApplyEmotionalAffinityModifier(EmotionalAffinityModifier.Create("test.fire",EmotionalType.Fire,DamageEffectiveness.Immune));
        target.ApplyEmotionalAffinityModifier(EmotionalAffinityModifier.Create("test.neutral",EmotionalType.Neutral,DamageEffectiveness.Weak));
        var profile=provider.Resolve(target,ElementalCombatRules.Matrix);
        DamageCalculator.Calculate(20,EmotionalType.Fire,profile,0,1).FinalAmount.Should().Be(15);
        var neutral=DamageCalculator.Calculate(20,EmotionalType.Neutral,profile,0,1);
        neutral.FinalAmount.Should().Be(20);
        neutral.Effectiveness.Should().Be(DamageEffectiveness.Neutral);
    }

    [Fact]
    public void Explicit_neutral_is_not_inherited_and_physical_magic_categories_are_independent()
    {
        var hero=Combatant.CreateAlly("character.mina","Mina","Guard",100,naturalEmotionalType:EmotionalType.Fire);
        var pure=CombatantSkill.Create("skill.test.hit","Frappe","Damage","SingleEnemy","Damage",0,0,10,
            emotionalRegister:"Neutral");
        ElementalCombatRules.AttackElement(hero,pure).Should().Be(EmotionalType.Neutral);
        ElementalCombatRules.AttackElement(hero,TacticalBasicAttack.For(hero)).Should().Be(EmotionalType.Neutral);
        ElementalCombatRules.SkillElement(PorteurInnate.Skill()).Should().Be(EmotionalType.Fire);
        ElementalCombatRules.SkillElement(PrologueEnemySkills.FlameBreathing()).Should().Be(EmotionalType.Fire);
        ElementalCombatRules.SkillElement(AnnexEnemySkills.StoneThrow(4)).Should().Be(EmotionalType.Earth);
        AnnexEnemySkills.StoneThrow(4).Category.Should().Be("Physical");
        AnnexEnemySkills.StoneThrow(4).BasePower.Should().Be(8);
        ElementalCombatRules.SkillElement(AnnexEnemySkills.Filaments(0)).Should().Be(EmotionalType.Neutral);
        AnnexEnemySkills.Filaments(0).Category.Should().Be("Magic");
        AnnexEnemySkills.Filaments(0).BasePower.Should().Be(6);
    }

    [Fact]
    public void Alteration_adds_only_a_temporary_new_element_weakness()
    {
        var analyst=CombatantSkill.Create(ThomasTalents.Analyst,"Analyse","Damage","SingleEnemy","Damage",0,0,11,
            tags:[ThomasTalents.Node(2,4)],emotionalRegister:"Neutral");
        var satyr=Combatant.CreateAlly("character.thomas","Satyr","Support",100,skills:[analyst]);
        var wolf=Combatant.CreateEnemy("intro.wolf","Loup","Guard",100,speed:1);
        var battle=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(satyr,new SideBattlePosition(SideBattleRank.Front,0))],[(wolf,new SideBattlePosition(SideBattleRank.Front,0))],
            DateTime.UtcNow,emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        var alteration=CombatantSkill.Create(ThomasTalents.Alteration,"Altération","Debuff","SingleEnemy","ThomasAlteration",0,0,0,
            emotionalRegister:"Ice");
        ThomasTalents.SelectableElements(battle.EmotionalAffinityMatrix).Should().HaveCount(8).And.NotContain("neutral");
        ThomasTalents.ApplyAlteration(battle,satyr,wolf,alteration);
        var profile=provider.Resolve(wolf,battle.EmotionalAffinityMatrix);
        profile.EffectivenessAgainst(EmotionalType.Fire).Should().Be(DamageEffectiveness.Weak);
        profile.EffectivenessAgainst(EmotionalType.Ice).Should().Be(DamageEffectiveness.Weak);
        ElementalCombatRules.AttackElement(wolf,PrologueEnemySkills.FlameBreathing()).Should().Be(EmotionalType.Neutral);
        wolf.TickStatusEffects(CombatTime.TicksPerTurn*(ThomasTalents.AlterationTurns+1));
        provider.Resolve(wolf,battle.EmotionalAffinityMatrix).EffectivenessAgainst(EmotionalType.Ice).Should().Be(DamageEffectiveness.Neutral);
        ElementalCombatRules.AttackElement(wolf,PrologueEnemySkills.FlameBreathing()).Should().Be(EmotionalType.Fire);
    }

    [Theory]
    [InlineData("fire","Weak")]
    [InlineData("water","Neutral")]
    [InlineData("neutral","Neutral")]
    public void Preview_and_real_hit_use_same_species_rule(string element,string expected)
    {
        var skill=CombatantSkill.Create("skill.test","Test","Damage","SingleEnemy","Damage",0,0,20,
            category:"Magic",emotionalRegister:element);
        var hero=Combatant.CreateAlly("character.player.self","Porteur","Guard",100,skills:[skill]);
        hero.ApplyEquipmentCombatModifiers(100,0,0);
        var wolf=Combatant.CreateEnemy("intro.wolf","Loup","Guard",100,speed:1);
        var fight=TacticalCombat.Create(CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(hero,new SideBattlePosition(SideBattleRank.Front,0))],[(wolf,new SideBattlePosition(SideBattleRank.Front,0))],
            DateTime.UtcNow,emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        var preview=TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single().Combatant.Skills
            .Single(s=>s.Key==skill.Key).TargetPreviews!.Single();
        (preview.Effectiveness??"Neutral").Should().Be(expected);
        var result=new CombatSkillEffectResolver().Resolve(fight,hero,skill,[wolf]);
        result.LogEntries.Any(e=>e.Type=="WeaknessHit").Should().Be(expected=="Weak");
        wolf.CurrentVitality.Should().BeLessThan(100);
        var dto=CombatantRuntimeDto.FromDomain(wolf,0,ElementalCombatRules.Matrix);
        dto.IncomingAffinities.Select(a=>a.IncomingRegister).Should().BeEquivalentTo(ElementalCombatRules.ActiveTypes.Select(t=>t.ToString().ToLowerInvariant()));
    }
}
