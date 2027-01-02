using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Canonical campaign conditions shared by enemy skills and items.
/// Each definition supplies duration, strength and interpretation; combat
/// rules continue to own timing, critical rolls and applied impacts.</summary>
public static class CampaignStatusCatalog
{
    public const string PoisonKey="poison",SlowKey="slow",CurseKey="curse",BlindKey="status.blind",DazzledKey="status.dazzled";
    public const string BurningKey="status.burning", RecoveryKey="status.recovery";
    public static SkillStatusEffectSpec Recovery{get;}=new(RecoveryKey,"Récupération",StatusEffectKind.HealOverTime,5,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public const string ParalysisKey="status.paralysis", GalvanizedKey="status.galvanized";
    public const string ProtectionKey="status.protection", WeaknessKey="status.weakness";
    public static SkillStatusEffectSpec Protection{get;}=new(ProtectionKey,"Protection",StatusEffectKind.StatModifier,
        20,5*CombatTime.TicksPerTurn+1,Stat:CombatStat.Defense,MagnitudeIsPercentOfBaseStat:true);
    public static SkillStatusEffectSpec Weakness{get;}=new(WeaknessKey,"Faiblesse",StatusEffectKind.StatModifier,
        -10,5*CombatTime.TicksPerTurn+1,Stat:CombatStat.Defense,MagnitudeIsPercentOfBaseStat:true);
    public const string HasteKey="status.haste", BleedingKey="status.bleeding";
    public const int BleedingPercent=7,HastePercent=10;
    public static SkillStatusEffectSpec Haste{get;}=new(HasteKey,"Célérité",StatusEffectKind.StatModifier,
        HastePercent,5*CombatTime.TicksPerTurn+1,Stat:CombatStat.Speed,MagnitudeIsPercentOfBaseStat:true);
    public static SkillStatusEffectSpec Bleeding{get;}=new(BleedingKey,"Saignement",StatusEffectKind.DamageOverTime,
        BleedingPercent,5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public const string WeakenedKey="status.weakened";
    public static SkillStatusEffectSpec Weakened{get;}=new(WeakenedKey,"Affaiblie",StatusEffectKind.StatModifier,-10,5*CombatTime.TicksPerTurn+1,Stat:CombatStat.None,MagnitudeIsPercentOfBaseStat:true);
    public const int GalvanizedAttackPercent=10;
    public static SkillStatusEffectSpec Galvanized{get;}=new(GalvanizedKey,"Galvanisé",StatusEffectKind.StatModifier,
        GalvanizedAttackPercent,5*CombatTime.TicksPerTurn+1,Stat:CombatStat.None,MagnitudeIsPercentOfBaseStat:true);
    public static int Stacks(Combatant actor,string key)=>actor.StatusEffects.FirstOrDefault(e=>e.Key==key)?.Stacks??0;
    // Compound state modifiers are authored once and projected by the same catalog.
    public static IReadOnlyList<(CombatStat Stat,int Percent)> BaseStatModifiers(string key,int magnitude,int stacks)=>key switch
    {
        BurningKey=>[(CombatStat.AttackPower,-BurningAttackPenalty*stacks)],
        CurseKey=>[(CombatStat.Speed,-CurseSpeedPenalty)],
        WeakenedKey=>[(CombatStat.AttackPower,magnitude*stacks),(CombatStat.MagicAttack,magnitude*stacks)],
        GalvanizedKey=>[(CombatStat.AttackPower,magnitude),(CombatStat.MagicAttack,magnitude)],
        SatyrTalents.FrostArmorStatus=>[(CombatStat.Defense,magnitude),(CombatStat.MagicDefense,magnitude)],
        _=>[]
    };
    public static int AdditionalStatPercent(Combatant actor,CombatStat stat)=>actor.StatusEffects.Sum(e=>
        BaseStatModifiers(e.Key,e.Magnitude,e.Stacks).Where(m=>m.Stat==stat).Sum(m=>m.Percent));
    public static bool KeepsThroughLastActivation(string key)=>key is DazzledKey or ParalysisKey or GalvanizedKey or ProtectionKey or WeaknessKey or HasteKey or WeakenedKey
        or HizumiWaterTalents.FocusKey or MinaDarkTalents.VowsKey or SatyrTalents.LightningMark or SatyrTalents.FrostArmorStatus or SatyrTalents.ColossusStatus or SatyrTalents.ColossusTaunt;
    public static SkillStatusEffectSpec Paralysis{get;}=new(ParalysisKey,"Paralysie",StatusEffectKind.Stun,0,CombatTime.TicksPerTurn+1);
    public const int BurningAttackPenalty=5;
    public static SkillStatusEffectSpec Burning{get;}=new(BurningKey,"Embrasement",StatusEffectKind.DamageOverTime,7,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public const string BlindLabel="Aveuglement";
    public const int CurseSpeedPenalty=10,CursePercent=7;
    public const int DazzledPenalty=15,DazzledTurns=3;
    public static SkillStatusEffectSpec Poison{get;}=new(PoisonKey,"Poison",StatusEffectKind.DamageOverTime,7,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public static SkillStatusEffectSpec Slow{get;}=new(SlowKey,"Ralentissement",StatusEffectKind.StatModifier,-30,
        5*CombatTime.TicksPerTurn,Stat:CombatStat.Speed,MagnitudeIsPercentOfBaseStat:true);
    public static SkillStatusEffectSpec Curse{get;}=new(CurseKey,"Malédiction",StatusEffectKind.DamageOverTime,CursePercent,
        5*CombatTime.TicksPerTurn,CombatTime.TicksPerTurn,MagnitudeIsPercentOfMax:true);
    public static SkillStatusEffectSpec Blind{get;}=new(BlindKey,BlindLabel,StatusEffectKind.Blind,0,CombatTime.TicksPerTurn+1);
    public static SkillStatusEffectSpec Dazzled{get;}=new(DazzledKey,"Ébloui",StatusEffectKind.StatModifier,-DazzledPenalty,
        DazzledTurns*CombatTime.TicksPerTurn+1,Stat:CombatStat.Accuracy);
    // Keep the modifier through the recipient's third complete activation.
    internal static void ExpireAfterActivation(TacticalCombat battle,Combatant actor)
    {
        var clock=battle.StatusClockFor(actor.Id.Value);
        foreach(var key in actor.StatusEffects.Where(e=>(e.Key is DazzledKey or ParalysisKey or GalvanizedKey or ProtectionKey or WeaknessKey or HasteKey or WeakenedKey)
                &&clock>=e.ExpiresAtTick-1).Select(e=>e.Key).ToArray())
            actor.RemoveStatusEffect(key);
        SatyrTalents.ExpireMarkAfterActivation(battle,actor);
        SatyrTalents.ExpireIceAfterActivation(battle,actor);
    }
    public static bool Replaces(CombatStatusEffect effect)=>
        (effect.Key==SlowKey&&effect.IsMagnitudePercentOfBaseStat)||effect.Key is DazzledKey or GalvanizedKey or HizumiWaterTalents.FocusKey;
    public static bool FixedMagnitude(SkillStatusEffectSpec spec)=>
        ((spec.Key is PoisonKey or BurningKey or BleedingKey)&&spec.MagnitudeIsPercentOfMax)||spec.Key==CurseKey||spec.Key==DazzledKey;
    public static CombatStatusEffect Create(SkillStatusEffectSpec spec,int clock,Guid? source=null,string? action=null,string? caster=null)
        =>CombatStatusEffect.Create(spec.Key,spec.DisplayName,spec.Kind,clock,spec.DurationTicks,spec.Magnitude,
            stacks:spec.Stacks,tickInterval:spec.TickInterval,stat:spec.Stat,emotionalType:spec.EmotionalType,
            isMagnitudePercentOfMax:spec.MagnitudeIsPercentOfMax,isMagnitudePercentOfBaseStat:spec.MagnitudeIsPercentOfBaseStat,
            isPermanent:spec.IsPermanent,sourceCombatantId:source,affinityOutcome:spec.AffinityOutcome,affinityPriority:spec.AffinityPriority,
            sourceActionName:action,sourceCasterName:caster);
}
