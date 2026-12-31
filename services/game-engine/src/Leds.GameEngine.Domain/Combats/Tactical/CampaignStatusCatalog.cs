using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Canonical campaign conditions shared by enemy skills and items.
/// Each definition supplies duration, strength and interpretation; combat
/// rules continue to own timing, critical rolls and applied impacts.</summary>
public static class CampaignStatusCatalog
{
    public const string PoisonKey="poison",SlowKey="slow",CurseKey="curse",BlindKey="status.blind",DazzledKey="status.dazzled";
    public const string BurningKey="status.burning";
    public const string ParalysisKey="status.paralysis";
    public static SkillStatusEffectSpec Paralysis{get;}=new(ParalysisKey,"Paralysie",StatusEffectKind.Stun,0,CombatTime.TicksPerTurn+1);
    public const int BurningAttackPenalty=5;
    public static SkillStatusEffectSpec Burning{get;}=new(BurningKey,"Embrasement",StatusEffectKind.DamageOverTime,7,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public const string BlindLabel="Aveuglement";
    public const int CurseSpeedPenalty=10;
    public const int DazzledPenalty=15,DazzledTurns=3;
    public static SkillStatusEffectSpec Poison{get;}=new(PoisonKey,"Poison",StatusEffectKind.DamageOverTime,7,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public static SkillStatusEffectSpec Slow{get;}=new(SlowKey,"Ralentissement",StatusEffectKind.StatModifier,-30,
        5*CombatTime.TicksPerTurn,Stat:CombatStat.Speed,MagnitudeIsPercentOfBaseStat:true);
    public static SkillStatusEffectSpec Curse{get;}=new(CurseKey,"Malédiction",StatusEffectKind.DamageOverTime,3,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn);
    public static SkillStatusEffectSpec Blind{get;}=new(BlindKey,BlindLabel,StatusEffectKind.Blind,0,CombatTime.TicksPerTurn+1);
    public static SkillStatusEffectSpec Dazzled{get;}=new(DazzledKey,"Ébloui",StatusEffectKind.StatModifier,-DazzledPenalty,
        DazzledTurns*CombatTime.TicksPerTurn+1,Stat:CombatStat.Accuracy);
    // Keep the modifier through the recipient's third complete activation.
    internal static void ExpireAfterActivation(TacticalCombat battle,Combatant actor)
    {
        var clock=battle.StatusClockFor(actor.Id.Value);
        if(actor.StatusEffects.Any(e=>e.Key==DazzledKey&&clock>=e.ExpiresAtTick-1))
            actor.RemoveStatusEffect(DazzledKey);
        if(actor.StatusEffects.Any(e=>e.Key==ParalysisKey&&clock>=e.ExpiresAtTick-1))
            actor.RemoveStatusEffect(ParalysisKey);
        SatyrTalents.ExpireMarkAfterActivation(battle,actor);
        SatyrTalents.ExpireIceAfterActivation(battle,actor);
    }
    public static bool Replaces(CombatStatusEffect effect)=>
        (effect.Key==SlowKey&&effect.IsMagnitudePercentOfBaseStat)||effect.Key==DazzledKey;
    public static bool FixedMagnitude(SkillStatusEffectSpec spec)=>
        ((spec.Key is PoisonKey or BurningKey)&&spec.MagnitudeIsPercentOfMax)||spec.Key==CurseKey||spec.Key==DazzledKey;
    public static CombatStatusEffect Create(SkillStatusEffectSpec spec,int clock,Guid? source=null,string? action=null,string? caster=null)
        =>CombatStatusEffect.Create(spec.Key,spec.DisplayName,spec.Kind,clock,spec.DurationTicks,spec.Magnitude,
            stacks:spec.Stacks,tickInterval:spec.TickInterval,stat:spec.Stat,emotionalType:spec.EmotionalType,
            isMagnitudePercentOfMax:spec.MagnitudeIsPercentOfMax,isMagnitudePercentOfBaseStat:spec.MagnitudeIsPercentOfBaseStat,
            isPermanent:spec.IsPermanent,sourceCombatantId:source,affinityOutcome:spec.AffinityOutcome,affinityPriority:spec.AffinityPriority,
            sourceActionName:action,sourceCasterName:caster);
}
