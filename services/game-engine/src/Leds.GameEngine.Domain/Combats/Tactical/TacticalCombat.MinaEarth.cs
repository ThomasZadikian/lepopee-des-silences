using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public Combatant? ActiveMinaGolem => _allies.FirstOrDefault(a=>MinaEarthTalents.IsGolem(a)&&!a.IsDefeated);
    public Combatant? PendingMinaGolem=>_allies.FirstOrDefault(a=>MinaEarthTalents.IsGolem(a)&&a.StatusEffects.Any(e=>e.Key==MinaEarthTalents.GolemLifetime));
    public Combatant? MinaGolemOwner(Combatant golem)=>_allies.FirstOrDefault(a=>a.Id.Value==
        golem.StatusEffects.FirstOrDefault(e=>e.Key==MinaEarthTalents.GolemLifetime)?.FirstStackSourceId);
    public bool CanSummonMinaGolem(Combatant actor)=>_allies.Contains(actor)&&!actor.IsDefeated&&MinaEarthTalents.Has(actor,5)&&PendingMinaGolem==null;
    public Combatant? SummonMinaGolem(Combatant actor)
    {
        if(!CanSummonMinaGolem(actor))return null;
        // Already settled summons have no initiative, inventory, character instance or XP.
        foreach(var old in _allies.Where(MinaEarthTalents.IsGolem).ToArray())
        {
            _allies.Remove(old);_positions.Remove(old.Id.Value);_activationCounts.Remove(old.Id.Value);
            _lastActivationUsedMagic.Remove(old.Id.Value);_cannotRevive.Remove(old.Id.Value);_turnStates.Remove(old.Id.Value);
        }
        // Fixed authored vitals; the invocation is not a fifth playable character.
        var golem=Combatant.Create(CombatantId.New(),MinaEarthTalents.GolemDefinition,"Ourson · Golem",
            CombatantSide.Player,"Summon",UsesCampaignBalance?CampaignCombatBalance.GolemVitality:100,UsesCampaignBalance?CampaignCombatBalance.GolemVitality:100,UsesCampaignBalance?CampaignCombatBalance.GolemGuard:20,UsesCampaignBalance?CampaignCombatBalance.GolemGuard:20,0,0,[],defense:UsesCampaignBalance?CampaignCombatBalance.GolemDefense:0,magicDefense:UsesCampaignBalance?CampaignCombatBalance.GolemDefense:0,maxMana:0,
            naturalEmotionalType:EmotionalType.Earth,sourceDefinitionKey:MinaEarthTalents.GolemDefinition);
        var deadline=StatusClockFor(actor.Id.Value)+2*CombatTime.TicksPerTurn;
        golem.ApplyStatusEffect(CombatStatusEffect.Create(MinaEarthTalents.GolemLifetime,"Golem de terre",StatusEffectKind.StatModifier,
            0,1,magnitude:deadline,isPermanent:true,sourceCombatantId:actor.Id.Value,sourceActionName:"Golem de terre",sourceCasterName:actor.DisplayName));
        _allies.Add(golem);_positions.Add(golem.Id.Value,new(SideBattleRank.Front,Run.MaxPartySize));
        _activationCounts.Add(golem.Id.Value,0);_lastActivationUsedMagic.Add(golem.Id.Value,false);_cannotRevive.Add(golem.Id.Value);
        return golem;
    }
    public bool MinaGolemDue(Combatant golem)
    {
        var owner=MinaGolemOwner(golem);
        var marker=golem.StatusEffects.FirstOrDefault(e=>e.Key==MinaEarthTalents.GolemLifetime);
        return marker!=null&&(golem.IsDefeated||owner==null||owner.IsDefeated||StatusClockFor(owner.Id.Value)>=marker.Magnitude);
    }
    private void TickMinaGolem(Combatant owner)
    {
        if(ActiveMinaGolem is not {} golem||MinaGolemOwner(golem)!=owner)return;
        var earlier=StatusClockFor(golem.Id.Value);
        var periodicBefore=PeriodicStatusSnapshot.Capture(golem,earlier);
        var statesBefore=NonVitalityStatusSnapshot.Capture(golem,earlier);
        _activationCounts[golem.Id.Value]++;
        var clock=StatusClockFor(golem.Id.Value);
        var ticks=golem.TickStatusEffects(clock,periodicCritical:(effect,scheduled,amount)=>RollPeriodicCritical(golem,effect,scheduled,amount));
        CampaignStatusCatalog.ExpireAfterActivation(this,golem);
        var recovery=RecoverFromMinaBleeding(ticks);
        var periodicAfter=PeriodicStatusSnapshot.Capture(golem,clock);
        var statesAfter=NonVitalityStatusSnapshot.Capture(golem,clock);
        if(ticks.Count>0||periodicBefore.Count>0||NonVitalityStatusSnapshot.StateChanged(statesBefore,statesAfter))
            _activationStatusTicks.Add(new ActivationTicks(golem.Id.Value,golem.DisplayName,ticks,
                periodicAfter,periodicBefore,statesAfter,statesBefore,BleedingRecoveries:recovery));
        if(golem.IsDefeated)OnCombatantDefeated(golem.Id.Value);
    }
    public void SettleMinaGolem(Combatant golem)
    {
        golem.RemoveStatusEffect(MinaEarthTalents.GolemLifetime);
        if(!golem.IsDefeated)golem.ApplyVitalityDamage(golem.CurrentVitality);
    }
}
