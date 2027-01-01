using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    // One cast, one mana spend, one cooldown. Real individually resolved impacts
    // use the ordinary damage path and independent deterministic strike seeds.
    private CombatSkillEffectResolution ResolveMinaWhirlwind(TacticalCombat battle,Combatant mina,CombatantSkill skill,IReadOnlyCollection<Combatant> targets)
    {
        var fighters=battle.Allies.Concat(battle.Enemies).ToArray();
        ConsumeResources(battle,mina,skill,targets.First());
        int count=MinaWindTalents.Sweeps(mina,skill)
            ?MinaWindTalents.HitCount(DeterministicCombatRoll.UnitInterval(FormattableString.Invariant($"mina-whirlwind|{battle.Id.Value:N}|{mina.Id.Value:N}|{battle.CurrentTick}"))):1;
        var events=new List<TacticalCombatEventDto>(count);
        var log=new List<CombatLogEntryDto>();
        var poisoned=new HashSet<Guid>();
        for(int hit=1;hit<=count&&!mina.IsDefeated;hit++)
        {
            var recipients=targets.Where(t=>t.Side!=mina.Side&&!t.IsDefeated).ToArray();
            if(recipients.Length==0)break;
            var before=TacticalImpactRecorder.Capture(fighters,includeStateEffects:true,combat:battle);
            var hitLog=new List<CombatLogEntryDto>();var following=new List<TacticalCombatEventDto>();
            var landed=ResolveDamage(battle,mina,skill,recipients,hitLog,[],allowCounterGuard:false,out _,
                damageMultiplier:IntrinsicSkillDamageMultiplier(battle,mina,skill),strikeIndex:hit,talentEvents:following);
            ApplyMinaDarkPoison(battle,mina,skill,recipients.Where(t=>landed.Contains(t.Id.Value)&&poisoned.Add(t.Id.Value)),hitLog);
            bool final=hit==count||mina.IsDefeated||recipients.All(t=>t.IsDefeated);
            if(final)PayMinaDarkAttack(battle,mina,skill,hitLog);
            events.Add(TacticalCombatEventDto.Skill(mina.Id.Value,mina.DisplayName,skill.Key,skill.DisplayName,mina.Id.Value,
                TacticalImpactRecorder.Diff(before,fighters,hitLog,battle),visual:"mina-whirlwind") with
                {
                    StrikeNumber=hit,StrikeTotal=final?hit:count,
                    ThreatenedTargetIds=recipients.Select(t=>t.Id.Value).ToArray(),
                    HallSconcesExtinguishedBy=HallSconcesExtinguishedBy(hitLog)
                });
            events.AddRange(following);log.AddRange(hitLog);
        }
        // When combat ends early, the cue count is the actual number of impacts.
        int actual=events.Count(e=>e.SkillKey==skill.Key);
        for(int i=0;i<events.Count;i++)if(events[i].SkillKey==skill.Key)events[i]=events[i] with {StrikeTotal=actual};
        return new(log,PrimaryEvents:events);
    }
}
