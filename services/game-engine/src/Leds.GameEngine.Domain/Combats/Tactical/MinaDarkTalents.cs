using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Obscurité. The two counters are durable combat data, not UI timers.</summary>
public static class MinaDarkTalents
{
    public const string MarkSkill="skill.mina.shadow-mark", VowsSkill="skill.mina.dark-vows";
    public const string EchoSkill="skill.mina.shadow-echo", BurstSkill="skill.mina.shadow-burst",
        PrayerSkill="skill.mina.last-breath", SacrificeSkill="skill.mina.dark-sacrifice";
    public const string MarkKey="mina.dark.shadow-mark", VowsKey="status.mina.dark-vows";
    public static string Dark(int rank)=>$"mina.dark.{rank}";
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==$"mina.crazy-diamond.{i}");
    public static bool Has(Combatant actor,int rank)=>MinaCombatKit.Talent(actor,"dark",rank);
    public static bool IsSkill(string key)=>key is MarkSkill or VowsSkill;
    public static CombatStatusEffect? Mark(Combatant target)=>MinaCombatKit.Find(target,MarkKey);
    public static CombatStatusEffect? Vows(Combatant actor)=>MinaCombatKit.Find(actor,VowsKey);
    public static bool Echoes(Combatant actor,CombatantSkill skill)=>skill.Key==MinaCombatKit.StandProud&&Has(actor,1)&&skill.SkillType=="Damage";
    public static bool Sacrifices(Combatant actor,CombatantSkill skill)=>Has(actor,5)&&Vows(actor)!=null&&skill.SkillType=="Damage"
        &&skill.Key is not (EchoSkill or BurstSkill or SacrificeSkill or MinaEarthTalents.Burst);
    public static int VowCost(Combatant actor)=>Math.Max(1,MinaCombatKit.Percent(actor.MaxVitality,15));
    public static int AttackCost(Combatant actor)=>Math.Max(1,MinaCombatKit.Percent(actor.MaxVitality,3));
    public static decimal DamageMultiplier(Combatant actor)=>Vows(actor)!=null?1.25m:1m;
    public static int EchoDamage(int actual)=>MinaCombatKit.Percent(actual,25);
    public static int BurstDamage(int stored)=> (int)Math.Min(int.MaxValue,Math.Round(stored*1.25m,MidpointRounding.AwayFromZero));
    public static int PrayerHeal(int sacrificed)=>MinaCombatKit.Percent(sacrificed,50);
    public static IEnumerable<CombatantSkill> Skills(IReadOnlyCollection<string> tags)
    {
        if(tags.Contains(Dark(2)))yield return CombatantSkill.Create(MarkSkill,"Marque des ombres","Damage","SingleEnemy","Damage",
            14,0,2,tags:tags,category:"Physical",emotionalRegister:"Darkness",cooldown:4,tacticalRange:3);
        if(tags.Contains(Dark(3)))yield return CombatantSkill.Create(VowsSkill,"Vœux sombres","Buff","Self","MinaDarkVows",
            19,0,0,tags:tags,category:"Physical",emotionalRegister:"Darkness",cooldown:3);
    }
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        MarkSkill=>"Frappe un ennemi et pose un sceau. Pendant deux tours de Mina, mémorise les PV réellement perdus par la cible sans annuler les dégâts. À l’expiration, répartit 125 % entre les ennemis vivants. Le sceau subsiste si la cible tombe.",
        VowsSkill=>"Sacrifie 15 % des PV maximum de Mina et augmente ses dégâts de 25 % pendant cinq tours."
            +(skill.Tags.Contains(Dark(4))?" Prière du dernier souffle : à l’expiration, récupère 50 % des PV sacrifiés pendant Vœux sombres.":"")
            +(skill.Tags.Contains(Dark(5))?" Sombrer dans la folie : chaque attaque coûte 3 % des PV maximum et inflige Poison aux ennemis touchés.":""),
        _=>null
    };

    // Track exactly the real vitality loss, across skills, ordinary attacks and periodic effects.
    // Special markers are manually settled at the owner's clock instead of the holder's.
    internal static void RecordMarkedDamage(Combatant target,int actual)
    {
        if(actual>0&&Mark(target) is {} mark)mark.AddStoredMagnitude(actual);
    }

    public static void SetMark(TacticalCombat battle,Combatant mina,Combatant target,int initialDamage)
    {
        if(target.IsDefeated)return;
        target.ReplaceStatusEffect(CombatStatusEffect.Create(MarkKey,"Marque des ombres",StatusEffectKind.StatModifier,
            battle.StatusClockFor(mina.Id.Value),2*CombatTime.TicksPerTurn,magnitude:Math.Max(0,initialDamage),
            sourceCombatantId:mina.Id.Value,sourceActionName:"Marque des ombres",sourceCasterName:mina.DisplayName));
    }

    public static int CastVows(TacticalCombat battle,Combatant mina)
    {
        var cost=VowCost(mina);
        if(mina.CurrentVitality<=cost)throw new DomainException("PV insuffisants pour Vœux sombres.");
        int stored=Vows(mina)?.Magnitude??0;
        var before=mina.CurrentVitality;mina.ApplyVitalityDamage(cost);
        int paid=before-mina.CurrentVitality;
        mina.ReplaceStatusEffect(CombatStatusEffect.Create(VowsKey,"Vœux sombres",StatusEffectKind.StatModifier,
            battle.StatusClockFor(mina.Id.Value),5*CombatTime.TicksPerTurn+1,
            magnitude:(int)Math.Min(int.MaxValue,(long)stored+paid),sourceCombatantId:mina.Id.Value,
            sourceActionName:"Vœux sombres",sourceCasterName:mina.DisplayName));
        return paid;
    }

    public static int PayAttack(Combatant mina)
    {
        if(mina.IsDefeated||Vows(mina) is not {} vows)return 0;
        int before=mina.CurrentVitality;
        mina.ApplyVitalityDamage(Math.Min(before,AttackCost(mina)));
        int paid=before-mina.CurrentVitality;
        vows.AddStoredMagnitude(paid);
        return paid;
    }

    public static void Remove(Combatant actor,string key)=>actor.RemoveStatusEffect(key);
}
