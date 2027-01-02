using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    internal void ResolveIceAutomatic(TacticalCombat battle,List<TacticalCombatEventDto> events,List<CombatLogEntryDto> log)
    {
        if(battle.Status!=CombatStatus.Active)return;
        var observed=battle.Allies.Concat(battle.Enemies).ToArray();
        foreach(var actor in battle.Allies.Where(a=>SatyrTalents.Effect(a,SatyrTalents.PendingIceBurst)!=null).ToArray())
        {
            var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
            var stored=SatyrTalents.ConsumeIceBurst(actor);
            var targets=battle.Enemies.Where(t=>!t.IsDefeated).ToArray();
            if(actor.IsDefeated||targets.Length==0||stored<=0)continue;
            var skill=SatyrTalents.BurstSkill();
            for(int i=0;i<targets.Length;i++)
            {
                var target=targets[i];int share=stored/targets.Length+(i<stored%targets.Length?1:0);
                if(share<=0)continue;
                target.ApplyDamage(share,physical:false);
                if(target.IsDefeated){battle.RegisterCombatantDefeated();battle.OnCombatantDefeated(target.Id.Value);}
            }
            var logs=new List<CombatLogEntryDto>{CreateLog("SkillUsed",$"Le colosse libère {stored} dégâts stockés.",actor,skill,targets)};
            events.Add(TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,skill.Key,skill.DisplayName,actor.Id.Value,
                TacticalImpactRecorder.Diff(before,observed,logs,battle),visual:"satyr-ice-burst") with {Automatic=true});
            log.AddRange(logs);
        }
        battle.FailIfAllAlliesDefeated();battle.CompleteIfAllEnemiesDefeated();
        if(battle.Status!=CombatStatus.Active)return;
        foreach(var target in battle.Enemies.Where(t=>t.IsDefeated&&SatyrTalents.Effect(t,SatyrTalents.SuspendedIce)!=null))SatyrTalents.ConsumeSuspendedIce(target);
        foreach(var target in battle.Enemies.Where(t=>!t.IsDefeated&&SatyrTalents.Effect(t,SatyrTalents.SuspendedIce)!=null).ToArray())
        {
            var mark=SatyrTalents.Effect(target,SatyrTalents.SuspendedIce)!;
            var actor=battle.Allies.FirstOrDefault(a=>a.Id.Value==mark.FirstStackSourceId);
            if(actor is not null&&!actor.IsDefeated&&battle.StatusClockFor(actor.Id.Value)<mark.Magnitude)continue;
            var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
            SatyrTalents.ConsumeSuspendedIce(target);
            var skill=SatyrTalents.FallSkill();if(battle.UsesCampaignBalance)skill=CampaignCombatBalance.Skill(skill);var logs=new List<CombatLogEntryDto>();var follow=new List<TacticalCombatEventDto>();
            if(actor is not null&&!actor.IsDefeated)
            {
                ResolveDamage(battle,actor,skill,[target],logs,[],allowCounterGuard:false,out _,talentEvents:follow);
                events.Add(TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,skill.Key,skill.DisplayName,target.Id.Value,
                    TacticalImpactRecorder.Diff(before,observed,logs,battle),visual:"satyr-stalactite-fall") with {Automatic=true});
                events.AddRange(follow);log.AddRange(logs);
            }
            else if(actor is not null)
                events.Add(TacticalCombatEventDto.Tick(target.Id.Value,target.DisplayName,TacticalImpactRecorder.Diff(before,observed,logs,battle)));
        }
        battle.FailIfAllAlliesDefeated();battle.CompleteIfAllEnemiesDefeated();
    }
}
