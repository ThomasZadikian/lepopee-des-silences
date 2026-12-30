using Godot;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Nodes;

internal static class CombatCriticalRulesProof
{
    static TacticalCombat Fight(Combatant actor,Combatant target,bool firstCrit=false,CombatId? id=null)
    {
        var matrix=EmotionalAffinityMatrixSnapshot.Create("test-neutral-immune",
            from attack in ElementalCombatRules.LegacyTypes.ToArray() from defense in ElementalCombatRules.LegacyTypes.ToArray()
            select new EmotionalAffinityRuleSnapshot(attack,defense,
                attack==EmotionalType.Neutral&&defense==EmotionalType.Effroi?DamageEffectiveness.Immune:DamageEffectiveness.Neutral,
                attack==EmotionalType.Neutral&&defense==EmotionalType.Effroi?0:1));
        return TacticalCombat.Create(id??CombatId.New(),RunId.New(),RoomId.New(),NodeId.New(),
            [(actor,new SideBattlePosition(SideBattleRank.Front,0))],
            [(target,new SideBattlePosition(SideBattleRank.Front,0))],
            DateTime.UtcNow,firstHitCriticalEnabled:firstCrit,emotionalAffinityMatrix:matrix);
    }
    static Combatant Hero(string key="character.player.self",int focus=0)
        =>Combatant.Create(CombatantId.New(),key,"Héros",CombatantSide.Player,"Protagonist",
            200,200,0,0,0,0,attackPower:20,magicAttack:20,focus:focus,speed:30,sourceDefinitionKey:key);
    static Combatant Target(int defense,int magicDefense=0)
        =>Combatant.CreateEnemy("test.target","Cible","Guard",200,defense:defense,magicDefense:magicDefense,
            speed:1,naturalEmotionalType:EmotionalType.Effroi);
    internal static void Verify()
    {
        var resolver=new CombatSkillEffectResolver();
        foreach(var (key,def,magicDef,expected) in new[]{("character.player.self",0,200,20),
            ("character.player.self",20,0,10),("character.mina",20,0,10),("character.mina",0,200,20),
            ("character.mane",0,20,10),("character.mane",200,0,20)})
        {
            var actor=Hero(key);var target=Target(def,magicDef);var combat=Fight(actor,target);
            var view=TacticalCombatRuntimeDto.FromDomain(combat).Allies.Single().BasicAttack!;
            if(view.TargetPreviews!.Single().Amount!=expected)throw new Exception("La défense appropriée doit réduire la prévision d’une attaque neutre.");
            var result=resolver.Resolve(combat,actor,TacticalBasicAttack.For(actor),[target]);
            if(200-target.CurrentVitality!=expected||result.LogEntries.Any(e=>e.Type=="ImmuneHit"||e.Type=="CriticalHit"))
                throw new Exception("L’attaque de base doit respecter défense, neutralité et prévision.");
        }
        var critHero=Hero();var critTarget=Target(20);var critFight=Fight(critHero,critTarget,firstCrit:true);
        var crit=resolver.Resolve(critFight,critHero,TacticalBasicAttack.For(critHero),[critTarget]);
        if(critTarget.CurrentVitality!=184||!crit.LogEntries.Any(e=>e.Type=="CriticalHit"))
            throw new Exception("Le critique garanti doit fonctionner sur une attaque de base (10 × 1,6).");
        VerifyNaturalAndPeriodicCriticals(resolver);
        GD.Print("BASIC_DEFENSE_CRITICAL_OK");
    }
    private static void VerifyNaturalAndPeriodicCriticals(CombatSkillEffectResolver resolver)
    {
        var actor=Hero(focus:50);var target=Target(20);
        const string healKey="test.crit-heal",dotKey="test.crit-dot",hotKey="test.crit-hot";
        string DirectSeed(CombatId id,string key,Combatant recipient)=>$"crit|{id.Value:N}|1|{actor.Id.Value:N}|{recipient.Id.Value:N}|{key}";
        string TickSeed(CombatId id,string key,Combatant recipient,int tick)=>$"periodic-crit|{id.Value:N}|{recipient.Id.Value:N}|{key}|{tick}|{actor.Id.Value:N}|0";
        bool Crit(string seed)=>DeterministicCombatRoll.UnitInterval(seed)<.5;
        int turn=CombatTime.TicksPerTurn;
        // Select a deterministic seed that demonstrates both outcomes,
        // never a flaky test depending on a random 50% chance.
        var id=Enumerable.Range(1,10000).Select(i=>new CombatId(new Guid(i,0,0,new byte[8])))
            .First(id=>Crit(DirectSeed(id,TacticalBasicAttack.Key,target))&&
                Crit("heal|"+DirectSeed(id,healKey,actor))&&
                Crit(TickSeed(id,dotKey,target,turn))&&Crit(TickSeed(id,hotKey,actor,turn*2))&&
                !Crit(TickSeed(id,dotKey,target,turn*2)));
        var fight=Fight(actor,target,id:id);
        var hit=resolver.Resolve(fight,actor,TacticalBasicAttack.For(actor),[target]);
        if(target.CurrentVitality!=184||!hit.LogEntries.Any(e=>e.Type=="CriticalHit"))
            throw new Exception("Le Focus doit pouvoir déclencher un vrai critique d’attaque de base.");
        actor.ApplyVitalityDamage(80);
        var heal=CombatantSkill.Create(healKey,"Soin test","Heal","Self","Heal",0,0,10,category:"Magic",emotionalRegister:"Neutral");
        var before=TacticalImpactRecorder.Capture([actor],includeStateEffects:true,combat:fight);
        var healed=resolver.Resolve(fight,actor,heal,[actor]);
        var healImpact=TacticalImpactRecorder.Diff(before,[actor],healed.LogEntries,fight).Single();
        if(actor.CurrentVitality!=136||healImpact.VitalityDelta!=-16||!healImpact.Critical)
            throw new Exception("Soin critique direct : 10 × 1,6 et événement de rejeu.");
        void Apply(Combatant unit,string key,StatusEffectKind kind)
        {
            unit.ApplyStatusEffect(CombatStatusEffect.Create(key,key,kind,fight.StatusClockFor(unit.Id.Value),
                turn*2,magnitude:10,tickInterval:turn,sourceCombatantId:actor.Id.Value));
        }
        Apply(target,dotKey,StatusEffectKind.DamageOverTime);
        Apply(actor,hotKey,StatusEffectKind.HealOverTime);
        TacticalImpactDto Tick(string key)
        {
            fight.AdvanceToNextCombatant();
            var events=TacticalImpactRecorder.BuildTickEvents(fight);
            CombatDamageRecorder.Record(fight,events);
            return events.SelectMany(e=>e.Impacts).Single(i=>i.PeriodicEffect?.EffectKey==key);
        }
        var dot=Tick(dotKey);var hot=Tick(hotKey);var normal=Tick(dotKey);
        if(dot.VitalityDelta!=16||!dot.Critical||hot.VitalityDelta!=-16||!hot.Critical||normal.VitalityDelta!=10||
           normal.Critical||fight.DamageMeter.Snapshot().Entries.Single(e=>e.SkillName==dotKey).Periodic!=26||
           fight.DamageMeter.Snapshot().Entries.Single(e=>e.SkillName==dotKey).PeriodicCriticalHits!=1)
            throw new Exception("DoT/HoT : jets distincts, critique propagé au rejeu et compteur sans double comptage.");
        var existingHot=actor.StatusEffects.Single(e=>e.Key==hotKey);
        int expiry=existingHot.ExpiresAtTick, scheduled=existingHot.NextTickAtTick;
        actor.ApplyStatusEffect(CombatStatusEffect.Create(hotKey,hotKey,StatusEffectKind.HealOverTime,
            fight.StatusClockFor(actor.Id.Value),turn*5,magnitude:7,tickInterval:turn,sourceCombatantId:actor.Id.Value));
        if(existingHot.Stacks!=2||existingHot.ExpiresAtTick!=expiry||existingHot.NextTickAtTick!=scheduled)
            throw new Exception("Le HoT cumulé conserve la cadence et l’échéance originales.");
        var firstCritical=Crit(TickSeed(id,hotKey,actor,scheduled));
        var secondCritical=Crit(TickSeed(id,hotKey,actor,scheduled)[..^1]+"1");
        int expected=(firstCritical?CriticalHitCalibration.TacticalAmount(10):10)
            +(secondCritical?CriticalHitCalibration.TacticalAmount(7):7);
        var stacked=Tick(hotKey);
        if(stacked.VitalityDelta!=-expected||stacked.Critical!=(firstCritical||secondCritical)
            ||actor.StatusEffects.Any(e=>e.Key==hotKey))
            throw new Exception("Les deux puissances et leurs critiques sont indépendants ; l’échéance retire toutes les charges.");
        GD.Print("PERIODIC_STACKING_NATIVE_OK : soin cumulé, montants distincts, critiques par source et expiration.");
        GD.Print("HEAL_PERIODIC_CRITICAL_OK : soin direct, HoT et DoT, Focus, normal/critique, comptage.");
    }

}
