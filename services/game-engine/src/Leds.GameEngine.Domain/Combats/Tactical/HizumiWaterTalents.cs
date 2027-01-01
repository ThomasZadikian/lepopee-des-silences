using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Water talents use real guard (not HP and not a separate shield pool).
/// A durable contribution records only the part of the guard added by Hizumi.</summary>
public static class HizumiWaterTalents
{
    public const string Shield="skill.mane.water-shield", Serenity="skill.mane.serenity", Wave="skill.mane.wave";
    public const string WardKey="guard.hizumi.water", FocusKey="status.concentrated";
    public const int ConcentrationTurns=3;
    public const decimal RechargeFactor=.65m;
    public static string Water(int rank)=>$"mane.water.{rank}";
    public static bool IsRetiredTalent(string key)=>Enumerable.Range(1,5).Any(i=>key==ManeTalents.Node(2,i));
    public static bool IsSkill(string key)=>key is Shield or Serenity or Wave;
    public static bool Has(Combatant actor,int rank)=>actor.PermanentSkills.Any(s=>s.Tags.Contains(Water(rank)));
    public static bool Has(CombatantSkill skill,int rank)=>skill.Tags.Contains(Water(rank));
    public static CombatantSkill ShieldSkill(IReadOnlyCollection<string> tags)=>CombatantSkill.Create(
        Shield,"Bouclier aqueux","Buff","SingleAlly","ManeWaterShield",8,0,12,tags:tags,category:"Magic",emotionalRegister:"Water",cooldown:1);
    public static CombatantSkill SerenitySkill(IReadOnlyCollection<string> tags)=>CombatantSkill.Create(
        Serenity,"Sérénité","Buff","Self","ManeSerenity",17,0,0,tags:tags,category:"Magic",emotionalRegister:"Water",cooldown:5);
    public static CombatantSkill WaveSkill(IReadOnlyCollection<string> tags)=>CombatantSkill.Create(
        Wave,"Vague","Damage","AllEnemies","ManeWave",17,0,10,tags:tags,category:"Magic",emotionalRegister:"Water",cooldown:4,
        tacticalAreaShape:TacticalAreaShape.Map);
    public static CombatantSkill GuardForm(CombatantSkill skill)=>CombatantSkill.Create(skill.Key,skill.DisplayName,
        "Heal","SingleAlly","Heal",skill.ManaCost,0,skill.BasePower,tags:skill.Tags,category:"Magic",emotionalRegister:"Water",cooldown:skill.Cooldown);
    public static CombatantSkill WaveDamage(CombatantSkill skill)=>CombatantSkill.Create(skill.Key,skill.DisplayName,
        "Damage","AllEnemies","Damage",skill.ManaCost,0,skill.BasePower,tags:skill.Tags,category:"Magic",emotionalRegister:"Water",
        cooldown:skill.Cooldown,tacticalAreaShape:TacticalAreaShape.Map);
    public static decimal PrayerMultiplier(Combatant actor,CombatantSkill skill)=>
        skill.Key==HizumiLightTalents.Prayer&&Has(skill,4)&&ManeTalents.Effect(actor,FocusKey)!=null?1.20m:1m;
    public static void Concentrate(TacticalCombat battle,Combatant actor,CombatantSkill skill)=>
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(FocusKey,"Concentré",StatusEffectKind.StatModifier,battle.StatusClockFor(actor.Id.Value),
            ConcentrationTurns*CombatTime.TicksPerTurn+1,35,sourceCombatantId:actor.Id.Value,sourceActionName:skill.DisplayName,sourceCasterName:actor.DisplayName));
    internal static bool AdvanceConcentration(TacticalCombat battle,Combatant actor)
    {
        if(ManeTalents.Effect(actor,FocusKey) is not {} focus)return false;
        int now=battle.StatusClockFor(actor.Id.Value);
        // The casting activation is not a free fourth tick.
        bool tick=now>focus.ExpiresAtTick-ConcentrationTurns*CombatTime.TicksPerTurn-1;
        if(now>=focus.ExpiresAtTick-1)actor.RemoveStatusEffect(FocusKey);
        return tick;
    }
    public static int Ward(Combatant actor)=>Math.Min(actor.Guard,ManeTalents.Effect(actor,WardKey)?.Magnitude??0);
    public static void GrantWard(Combatant target,Combatant caster,int amount,string action)
    {
        if(amount<=0||target.IsDefeated)return;
        int previous=Ward(target);
        target.GainGuard(amount);
        target.ReplaceStatusEffect(CombatStatusEffect.Create(WardKey,"Garde aqueuse",StatusEffectKind.StatModifier,0,1,
            previous+amount,isPermanent:true,sourceCombatantId:caster.Id.Value,sourceActionName:action,sourceCasterName:caster.DisplayName));
    }
    // Ordinary guard is consumed first. Only the guard that actually blocked
    // this hit can be returned. Bypassed guard, HP damage and overkill never count.
    internal static int ConsumeWard(Combatant target,int guardBefore)
    {
        var ward=ManeTalents.Effect(target,WardKey);
        if(ward is null)return 0;
        int amount=Math.Min(guardBefore,ward.Magnitude);
        int consumed=Math.Clamp(guardBefore-target.Guard-(guardBefore-amount),0,amount);
        int remaining=amount-consumed;
        if(remaining==0)target.RemoveStatusEffect(WardKey);
        else ward.SetStoredMagnitude(remaining);
        return consumed;
    }
    public static int ReflectedDamage(int guardConsumed)=>ManeTalents.Percent(guardConsumed,50);
    public static string? Description(CombatantSkill skill)=>skill.Key switch
    {
        Shield=>"Offre à un allié autant de garde que le soin théorique de cette technique.",
        Serenity=>"Hizumi médite et gagne Concentré pendant 3 tours : ses recharges restantes diminuent de 35 % en plus du décompte normal.",
        Wave=>"Une vague d’eau offre de la garde à tous les alliés vivants et frappe tous les ennemis vivants.",
        _=>null
    };
}
