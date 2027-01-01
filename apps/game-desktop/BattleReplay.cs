using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using Unit=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatantRuntimeDto;

/// <summary>Presentation only. The session's immutable authoritative snapshot remains the sole command source.
/// Mirror opening/settleEvent in the historical client, including reverse opening impacts.</summary>
internal sealed class BattleReplay
{
    internal IReadOnlyList<Unit> Units { get; private set; }
    internal bool Sconces { get; private set; }
    internal IReadOnlyList<SentinelSealDto> Seals { get; private set; }
    private BattleReplay(IEnumerable<Unit> units,bool sconces,IReadOnlyList<SentinelSealDto> seals)
    { Units=units.ToArray();Sconces=sconces;Seals=seals; }
    internal static BattleReplay Open(TacticalCombatRuntimeDto after,IReadOnlyList<TacticalCombatEventDto> opening)
    {
        var units=Rewind(after.Allies.Concat(after.Enemies),opening);
        var spawned=opening.Where(e=>e.SpawnedId.HasValue).Select(e=>e.SpawnedId!.Value).ToHashSet();
        return new(units.Where(u=>!spawned.Contains(u.Combatant.Id)&&(!MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey)||u.Combatant.CurrentVitality>0||opening.Any(e=>e.TargetId==u.Combatant.Id))),
            after.HallSconcesExtinguished==true&&!opening.Any(e=>e.HallSconcesExtinguishedBy.HasValue),
            opening.Count==0?after.SentinelSeals??[]:[]);
    }
    private static bool Periodic(CombatantStatusEffectDto effect)=>effect.Kind is "DamageOverTime" or "HealOverTime";
    private static CombatantStatusEffectDto[] Status(CombatantRuntimeDto c,TacticalImpactDto impact,bool reverse)
    {
        var periodic=reverse?impact.PeriodicEffectsBefore:impact.PeriodicEffectsAfter;
        var other=reverse?impact.NonVitalityEffectsBefore:impact.NonVitalityEffectsAfter;
        var effects=c.StatusEffects.AsEnumerable();
        if(reverse&&impact.AppliedEffects is {Count:>0})
            effects=effects.Where(e=>!impact.AppliedEffects.Any(a=>a.Key==e.Key));
        var present=effects.ToArray();
        return [..periodic??present.Where(Periodic).ToArray(),..other??present.Where(e=>!Periodic(e)).ToArray()];
    }
    private static Unit Impact(Unit u,TacticalImpactDto impact,bool reverse)
    {
        var c=u.Combatant;
        int max=reverse?impact.MaxVitalityBefore??c.MaxVitality:impact.MaxVitalityAfter??c.MaxVitality;
        int hp=Math.Clamp(c.CurrentVitality+(reverse?impact.VitalityDelta:-impact.VitalityDelta),0,max);
        int guard=Math.Max(0,c.Guard+(reverse?impact.GuardAbsorbed-impact.GuardGranted:impact.GuardGranted-impact.GuardAbsorbed));
        int mana=Math.Clamp(c.Mana+(reverse?-impact.ManaRestored:impact.ManaRestored),0,c.MaxMana);
        return u with { Combatant=c with { MaxVitality=max,CurrentVitality=hp,Guard=guard,Mana=mana,StatusEffects=Status(c,impact,reverse) }};
    }
    internal static string? ChangedRank(TacticalCombatEventDto e,Guid id,bool reverse=false)
    {
        if(e.Kind=="Move"&&e.ActorId==id)return reverse?e.PreviousRank:e.Rank;
        var change=e.RankChanges?.FirstOrDefault(c=>c.CombatantId==id)
            ??e.AllyRedirects?.SelectMany(r=>r.RankChanges??[]).FirstOrDefault(c=>c.CombatantId==id);
        return reverse?change?.PreviousRank:change?.Rank;
    }
    private static Unit[] Rewind(IEnumerable<Unit> original,IEnumerable<TacticalCombatEventDto> events)
    {
        var units=original.ToArray();
        foreach(var e in events.Reverse())
            units=units.Select(u=>{
                var old=u;
                foreach(var imp in e.Impacts.Reverse().Where(h=>h.CombatantId==u.Combatant.Id))old=Impact(old,imp,true);
                return old with {Rank=ChangedRank(e,u.Combatant.Id,true)??old.Rank};
            }).ToArray();
        return units;
    }
    internal void Contact(TacticalCombatEventDto e)
    {
        Units=Units.Select(u=>{
            var next=u;
            foreach(var imp in e.Impacts.Where(h=>h.CombatantId==u.Combatant.Id))next=Impact(next,imp,false);
            return next;
        }).ToArray();
        if(e.HallSconcesExtinguishedBy.HasValue)Sconces=true;
        bool release=e.SkillKey is "skill.hall.sentinel.seal.release" or "skill.hall.sentinel.gate.release";
        var seals=Seals.Where(s=>!(release&&s.CasterId==e.ActorId)&&s.CasterId!=e.SentinelSeal?.CasterId
            && Units.Any(u=>u.Combatant.Id==s.CasterId&&u.Combatant.CurrentVitality>0)).ToList();
        if(e.SentinelSeal is {} seal)seals.Add(seal);
        Seals=seals;
    }
    internal void Finish(TacticalCombatEventDto e,TacticalCombatRuntimeDto after,IEnumerable<TacticalCombatEventDto> following)
    {
        var next=Units.Select(u=>u with {Rank=ChangedRank(e,u.Combatant.Id)??u.Rank}).ToList();
        if(e.SpawnedId is Guid id&&!next.Any(u=>u.Combatant.Id==id))
        {
            next.AddRange(Rewind(after.Allies.Concat(after.Enemies).Where(u=>u.Combatant.Id==id),following));
        }
        if(e.SkillKey is MinaEarthTalents.Burst or MinaEarthTalents.Return)next.RemoveAll(u=>MinaEarthTalents.IsGolem(u.Combatant.SourceDefinitionKey)&&u.Combatant.CurrentVitality==0);
        Units=next;
    }
}
