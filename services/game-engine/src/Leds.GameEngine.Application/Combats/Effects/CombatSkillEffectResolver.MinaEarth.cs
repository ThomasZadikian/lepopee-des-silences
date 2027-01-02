using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ApplyMinaRengorgement(ICombatContext combat,Combatant mina,CombatantSkill skill)
    {
        if(skill.Key==MinaEarthTalents.Rengorgement&&!mina.IsDefeated)
            ApplyStatusEffectSpec(combat,skill,CampaignStatusCatalog.Galvanized,mina,mina);
    }

    /// <summary>Settled by the same automatic turn driver as the delayed ice actions.
    /// No autonomous turn or player command is introduced for Ourson.</summary>
    internal void ResolveMinaGolemAutomatic(TacticalCombat battle,List<TacticalCombatEventDto> events,List<CombatLogEntryDto> log)
    {
        if(battle.PendingMinaGolem is not {} golem||!battle.MinaGolemDue(golem))return;
        var mina=battle.MinaGolemOwner(golem);
        var broken=golem.IsDefeated;
        var observed=battle.Allies.Concat(battle.Enemies).ToArray();
        var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
        battle.SettleMinaGolem(golem);
        if(mina==null)return;
        var targets=(broken?battle.Enemies:battle.Allies).Where(a=>!a.IsDefeated&&!MinaEarthTalents.IsGolem(a)).ToArray();
        var skill=broken?MinaEarthTalents.BurstSkill():MinaEarthTalents.ReturnSkill();
        var logs=new List<CombatLogEntryDto>();
        var next=new List<TacticalCombatEventDto>();
        if(broken)
        {
            if(targets.Length>0)ResolveDamage(battle,mina,skill,targets,logs,[],allowCounterGuard:false,out _,talentEvents:next,guaranteedHit:true);
            if(!mina.IsDefeated)ApplyStatusEffectSpec(battle,skill,CampaignStatusCatalog.Weakened,mina,mina);
            logs.Add(CreateLog("MinaGolemBroken","Le golem se brise et frappe tous les ennemis.",mina,skill,targets));
        }
        else
        {
            foreach(var ally in targets)ally.GainGuard(battle.UsesCampaignBalance?CampaignCombatBalance.GolemReturnGuard:15);
            logs.Add(CreateLog("MinaGolemReturned","Ourson reprend sa forme initiale.",mina,skill,targets));
        }
        var impacts=TacticalImpactRecorder.Diff(before,observed,logs,battle)
            .Select(i=>!broken&&i.CombatantId==golem.Id.Value?i with {VitalityCapacityOnly=true}:i).ToArray();
        events.Add(TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,golem.Id.Value,impacts,
            visual:broken?"mina-golem-burst":"mina-golem-return") with {Automatic=true});
        events.AddRange(next);
        log.AddRange(logs);
        battle.FailIfAllAlliesDefeated();battle.CompleteIfAllEnemiesDefeated();
    }
}
