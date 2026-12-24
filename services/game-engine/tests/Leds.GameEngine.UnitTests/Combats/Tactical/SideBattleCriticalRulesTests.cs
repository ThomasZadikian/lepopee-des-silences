using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Theory]
    [InlineData(0,12)]
    [InlineData(10,8)]
    [InlineData(20,6)]
    [InlineData(50,3)]
    public void NormalAttackAlwaysMitigatesAgainstDefenseWithoutAmplifying(int defense,int expected)
    {
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,100,0,0,0,0,attackPower:12,speed:30);
        var enemy=Combatant.CreateEnemy("enemy","Cible","Guard",100,defense:defense,speed:1);
        var battle=Make([(hero,SideBattleRank.Front)],[(enemy,SideBattleRank.Front)]);
        TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single().BasicAttack!.TargetPreviews!.Single().Amount.Should().Be(expected);
        new CombatSkillEffectResolver().Resolve(battle,hero,TacticalBasicAttack.For(hero),[enemy]);
        enemy.CurrentVitality.Should().Be(100-expected);
    }

    [Fact]
    public void FocusCriticalBasicAndHealMatchNeutralPreviewAndPersistInReplay()
    {
        var hero=Combatant.Create(CombatantId.New(),"hero","Héros",CombatantSide.Player,
            "Fighter",100,100,0,0,0,0,attackPower:20,focus:50,speed:30);
        var enemy=Combatant.CreateEnemy("enemy","Cible","Guard",100,defense:20,speed:1);
        const string healKey="test.critical.directheal";
        var id=CriticalId(id=>CriticalRoll($"crit|{id.Value:N}|1|{hero.Id.Value:N}|{enemy.Id.Value:N}|{TacticalBasicAttack.Key}")
            &&CriticalRoll($"heal|crit|{id.Value:N}|1|{hero.Id.Value:N}|{hero.Id.Value:N}|{healKey}"));
        var battle=CriticalFight(id,hero,enemy);
        var resolver=new CombatSkillEffectResolver();
        var before=TacticalImpactRecorder.Capture([enemy],true,battle);
        var attack=resolver.Resolve(battle,hero,TacticalBasicAttack.For(hero),[enemy]);
        var impact=TacticalImpactRecorder.Diff(before,[enemy],attack.LogEntries,battle).Single();
        (impact.VitalityDelta,impact.Critical,impact.Effectiveness).Should().Be((16,true,null));
        hero.ApplyVitalityDamage(50);
        var heal=CombatantSkill.Create(healKey,"Soin","Heal","Self","Heal",0,0,10,category:"Magic",emotionalRegister:"Neutral");
        before=TacticalImpactRecorder.Capture([hero],true,battle);
        var healing=resolver.Resolve(battle,hero,heal,[hero]);
        var healImpact=TacticalImpactRecorder.Diff(before,[hero],healing.LogEntries,battle).Single();
        (healImpact.VitalityDelta,healImpact.Critical).Should().Be((-16,true));
        hero.CurrentVitality.Should().Be(66);
    }

    [Fact]
    public void PeriodicCriticalIsPerOriginAndScheduledTickAndDoesNotRerollOnSave()
    {
        var caster=Combatant.Create(CombatantId.New(),"caster","Lanceur",CombatantSide.Player,
            "Fighter",100,100,0,0,0,0,focus:50,speed:30);
        var second=Combatant.Create(CombatantId.New(),"second","Second",CombatantSide.Player,
            "Fighter",100,100,0,0,0,0,focus:0,speed:20);
        var enemy=Combatant.CreateEnemy("enemy","Cible","Guard",200,speed:1);
        int turn=CombatTime.TicksPerTurn;
        const string dot="test.critical.dot",hot="test.critical.hot",env="test.critical.environment";
        var id=CriticalId(id=>CriticalRoll($"periodic-crit|{id.Value:N}|{enemy.Id.Value:N}|{dot}|{turn}|{caster.Id.Value:N}|0")
            &&CriticalRoll($"periodic-crit|{id.Value:N}|{caster.Id.Value:N}|{hot}|{2*turn}|{caster.Id.Value:N}|0"));
        var battle=CriticalFight(id,caster,enemy,second);
        caster.ApplyVitalityDamage(50);
        CombatStatusEffect Effect(Combatant holder,string key,StatusEffectKind kind,int amount,Guid? source)
            =>CombatStatusEffect.Create(key,key,kind,battle.StatusClockFor(holder.Id.Value),turn*2,
                amount,tickInterval:turn,sourceCombatantId:source);
        enemy.ApplyStatusEffect(Effect(enemy,dot,StatusEffectKind.DamageOverTime,10,caster.Id.Value));
        enemy.ApplyStatusEffect(Effect(enemy,dot,StatusEffectKind.DamageOverTime,10,second.Id.Value));
        enemy.ApplyStatusEffect(Effect(enemy,env,StatusEffectKind.DamageOverTime,3,null));
        caster.ApplyStatusEffect(Effect(caster,hot,StatusEffectKind.HealOverTime,10,caster.Id.Value));
        var restored=Reload(battle);

        foreach(var trial in new[]{battle,restored})
        {
            trial.AdvanceToNextCombatant(); // second ally
            trial.AdvanceToNextCombatant(); // enemy, both DoT sources
            var events=TacticalImpactRecorder.BuildTickEvents(trial);
            var impacts=events.SelectMany(e=>e.Impacts).ToArray();
            var critical=impacts.Single(i=>i.PeriodicEffect?.EffectKey==dot);
            (critical.VitalityDelta,critical.Critical).Should().Be((26,true));
            var environment=impacts.Single(i=>i.PeriodicEffect?.EffectKey==env);
            (environment.VitalityDelta,environment.Critical).Should().Be((3,false));
            CombatDamageRecorder.Record(trial,events);
            var meter=trial.DamageMeter.Snapshot().Entries.Single(e=>e.SkillName==dot);
            (meter.Periodic,meter.PeriodicCriticalHits,meter.Critical).Should().Be((26L,1L,0L));
            trial.AdvanceToNextCombatant(); // hot on caster
            var healing=TacticalImpactRecorder.BuildTickEvents(trial).SelectMany(e=>e.Impacts)
                .Single(i=>i.PeriodicEffect?.EffectKey==hot);
            (healing.VitalityDelta,healing.Critical).Should().Be((-16,true));
        }
    }

    private static bool CriticalRoll(string seed)=>DeterministicCombatRoll.UnitInterval(seed)<.5;
    private static CombatId CriticalId(Func<CombatId,bool> predicate)
        =>Enumerable.Range(1,10000).Select(i=>new CombatId(new Guid(i,0,0,new byte[8]))).First(predicate);
    private static TacticalCombat CriticalFight(CombatId id,Combatant caster,Combatant enemy,Combatant? second=null)
        =>TacticalCombat.Create(id,RunId.New(),RoomId.New(),NodeId.New(),
            second is null?[(caster,new(SideBattleRank.Front,0))]:[(caster,new(SideBattleRank.Front,0)),(second,new(SideBattleRank.Middle,1))],
            [(enemy,new(SideBattleRank.Front,0))],DateTime.UnixEpoch,emotionalAffinityMatrix:TestEmotionalAffinityMatrix.Create());
}
