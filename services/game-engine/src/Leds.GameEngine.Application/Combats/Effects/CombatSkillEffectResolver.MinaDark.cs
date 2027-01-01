using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ApplyMinaDarkPoison(ICombatContext combat,Combatant mina,CombatantSkill skill,
        IEnumerable<Combatant> landed,List<CombatLogEntryDto> logs)
    {
        if(!MinaDarkTalents.Sacrifices(mina,skill))return;
        foreach(var target in landed.Where(t=>!t.IsDefeated&&t.Side!=mina.Side).DistinctBy(t=>t.Id))
        {
            ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Poison,target,mina);
            logs.Add(CreateLog("StatusApplied",$"{target.DisplayName} subit Poison.",mina,skill,[target]));
        }
    }

    private static void PayMinaDarkAttack(TacticalCombat battle,Combatant mina,CombatantSkill skill,List<CombatLogEntryDto> logs)
    {
        if(!MinaDarkTalents.Sacrifices(mina,skill)||mina.IsDefeated)return;
        int paid=MinaDarkTalents.PayAttack(mina);
        if(paid>0)logs.Add(CreateLog("MinaDarkSacrifice",$"{mina.DisplayName} sacrifie {paid} PV.",mina,skill,[mina]));
        if(mina.IsDefeated){battle.RegisterCombatantDefeated();battle.OnCombatantDefeated(mina.Id.Value);}
    }

    private static CombatantSkill DarkAutomaticSkill(string key,string name)=>CombatantSkill.Create(key,name,"Damage","SingleEnemy",
        "Damage",0,0,0,category:"Physical",emotionalRegister:"Darkness");

    private static void ResolveMinaShadowEcho(TacticalCombat battle,Combatant mina,Combatant target,int actual,
        List<TacticalCombatEventDto> events,List<CombatLogEntryDto> logs)
    {
        int amount=MinaDarkTalents.EchoDamage(actual);
        if(amount<=0||target.IsDefeated)return;
        var observed=battle.Allies.Concat(battle.Enemies).ToArray();
        var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
        int dealt=ApplyMinaReactionDamage(battle,mina,target,amount);
        var skill=DarkAutomaticSkill(MinaDarkTalents.EchoSkill,"Ombre d’Ourson");
        var echoLog=new List<CombatLogEntryDto>{CreateLog("MinaShadowEcho",$"L’ombre d’Ourson frappe {target.DisplayName} pour {dealt}.",mina,skill,[target])};
        events.Add(TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,target.Id.Value,
            TacticalImpactRecorder.Diff(before,observed,echoLog,battle),visual:"mina-shadow-echo") with {Automatic=true});
        logs.AddRange(echoLog);
    }

    internal void ResolveMinaDarkAutomatic(TacticalCombat battle,List<TacticalCombatEventDto> events,List<CombatLogEntryDto> logs)
    {
        var observed=battle.Allies.Concat(battle.Enemies).ToArray();
        // Sceaux live on the battlefield for the caster's two turns, even on a defeated holder.
        foreach(var holder in battle.Enemies.Where(t=>MinaDarkTalents.Mark(t)!=null).ToArray())
        {
            var mark=MinaDarkTalents.Mark(holder)!;
            var mina=battle.Allies.FirstOrDefault(a=>a.Id.Value==mark.FirstStackSourceId);
            if(mina==null){MinaDarkTalents.Remove(holder,MinaDarkTalents.MarkKey);continue;}
            if(!mina.IsDefeated&&battle.StatusClockFor(mina.Id.Value)<mark.ExpiresAtTick)continue;
            var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
            MinaDarkTalents.Remove(holder,MinaDarkTalents.MarkKey);
            var targets=battle.Enemies.Where(t=>!t.IsDefeated).OrderBy(t=>battle.PositionOf(t.Id.Value).Slot).ToArray();
            int total=MinaDarkTalents.BurstDamage(mark.Magnitude);
            var skill=DarkAutomaticSkill(MinaDarkTalents.BurstSkill,"Marque des ombres");
            var log=new List<CombatLogEntryDto>();
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];int share=total/targets.Length+(i<total%targets.Length?1:0);
                if(share<=0)continue;
                // The stored damage is already mitigated. Distribute once, then apply
                // the new hit's Ténèbres affinity and ordinary incoming protection/guard.
                int amount=ScaleDamage(share,ElementalCombatRules.PeriodicMultiplier(target,MinaDarkTalents.MarkKey));
                int dealt=ApplyMinaReactionDamage(battle,mina,target,amount);
                log.Add(CreateLog("MinaShadowBurst",$"La marque frappe {target.DisplayName} pour {dealt}.",mina,skill,[target]));
            }
            events.Add(TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,holder.Id.Value,
                TacticalImpactRecorder.Diff(before,observed,log,battle),visual:"mina-shadow-burst") with {Automatic=true,ThreatenedTargetIds=targets.Select(t=>t.Id.Value).ToArray()});
            logs.AddRange(log);
        }
        foreach(var mina in battle.Allies.Where(t=>MinaDarkTalents.Vows(t)!=null).ToArray())
        {
            var vows=MinaDarkTalents.Vows(mina)!;
            if(!mina.IsDefeated&&(battle.StatusClockFor(mina.Id.Value)<vows.ExpiresAtTick-1||battle.ActiveCombatantId==mina.Id.Value))continue;
            var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
            MinaDarkTalents.Remove(mina,MinaDarkTalents.VowsKey);
            int healed=0;
            if(!mina.IsDefeated&&!battle.HealingBlocked&&MinaDarkTalents.Has(mina,4))
            {
                healed=Math.Min(mina.MaxVitality-mina.CurrentVitality,MinaDarkTalents.PrayerHeal(vows.Magnitude));
                if(healed>0)mina.ApplyHeal(healed);
            }
            var skill=DarkAutomaticSkill(MinaDarkTalents.PrayerSkill,"Prière du dernier souffle");
            var log=new List<CombatLogEntryDto>();
            if(healed>0)log.Add(CreateLog("HealingApplied",$"{mina.DisplayName} récupère {healed} PV.",mina,skill,[mina]));
            events.Add(TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,mina.Id.Value,
                TacticalImpactRecorder.Diff(before,observed,log,battle),visual:healed>0?"mina-last-breath":"mina-vows-expire") with {Automatic=true});
            logs.AddRange(log);
        }
        battle.FailIfAllAlliesDefeated();battle.CompleteIfAllEnemiesDefeated();
    }
}
