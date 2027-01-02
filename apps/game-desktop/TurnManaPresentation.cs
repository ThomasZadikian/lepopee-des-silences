using Leds.GameEngine.Application.Combats.Dtos;

// View-only batching. The engine's resolved delta is never recomputed or lost.
// A mixed tick retains all non-mana impacts, status snapshots and flags.
internal static class TurnManaPresentation
{
    const string Key="combat.mana-regeneration";
    internal static TacticalCombatEventDto[] Coalesce(IEnumerable<TacticalCombatEventDto> source)
    {
        List<TacticalCombatEventDto> result=[];
        TacticalCombatEventDto? pending=null;
        foreach(var e in source)
        {
            if(pending!=null&&e.ActorId!=pending.ActorId){result.Add(pending);pending=null;}
            if(e.Kind==TacticalCombatEventDto.TickKind)
            {
                var mana=e.Impacts.Where(i=>i.PeriodicEffect?.EffectKey==Key&&i.ManaRestored>0).ToArray();
                if(mana.Length>0)
                {
                    var rest=e with{Impacts=e.Impacts.Where(i=>i.PeriodicEffect?.EffectKey!=Key||i.ManaRestored<=0).ToArray()};
                    if(!SideBattle.SilentTick(rest)||rest.Impacts.Count>0)result.Add(rest);
                    pending=(pending??TacticalCombatEventDto.Turn(e.ActorId,e.ActorName)) with{Impacts=[..(pending?.Impacts??[]),..mana]};
                    continue;
                }
                if(pending!=null){result.Add(e);continue;}
            }
            if(pending!=null)
            {
                if(e.Kind==TacticalCombatEventDto.TurnKind&&e.ActorId==pending.ActorId)
                {result.Add(e with{Impacts=[..e.Impacts,..pending.Impacts]});pending=null;continue;}
                result.Add(pending);pending=null;
            }
            result.Add(e);
        }
        if(pending!=null)result.Add(pending);
        return result.ToArray();
    }
}
