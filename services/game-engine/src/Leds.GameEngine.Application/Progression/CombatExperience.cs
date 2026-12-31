using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Progression;

/// <summary>Consumes authoritative action events once, independently of animation and replay.
/// Only the opening enemy roster is payable. An ally's score never divides another's reward.</summary>
public sealed class CombatExperience
{
    sealed class Credit(bool eligible)
    {
        public bool Eligible=eligible;
        public decimal Work;
        public readonly Dictionary<string,int> Actions=[];
        public void Once(string key,int points)=>Actions.TryAdd(key,points);
    }

    readonly Dictionary<Guid,TacticalCombatantRuntimeDto> allies,enemies;
    readonly Dictionary<Guid,Credit> credit;
    readonly Dictionary<Guid,Queue<(Guid Source,int Left)>> guard=[];
    readonly Dictionary<Guid,int> initialGuard=[];
    readonly HashSet<string> analyzed=new(StringComparer.Ordinal);
    readonly Dictionary<(Guid Target,string Key),Guid> support=[];
    readonly int attackBudget,careBudget;
    readonly Guid combatId;
    readonly ExperienceRules rules;

    public CombatExperience(TacticalCombatRuntimeDto start, ExperienceRules? balance=null)
    {
        rules=balance??ExperienceRules.Introduction;
        combatId=start.Id;
        allies=start.Allies.Where(a=>CharacterArts.IsEligible(a.Combatant.SourceDefinitionKey)).ToDictionary(a=>a.Combatant.Id);
        enemies=start.Enemies.ToDictionary(e=>e.Combatant.Id);
        credit=allies.ToDictionary(p=>p.Key,p=>new Credit(p.Value.Combatant.CurrentVitality>0));
        foreach(var (id,unit) in allies)
        {
            guard[id]=new();
            initialGuard[id]=unit.Combatant.Guard;
        }
        // Full credit for a fair share of the opening opposition or a quarter of one ally's health.
        var count=Math.Max(1,allies.Count);
        attackBudget=Math.Max(1,(enemies.Values.Sum(e=>e.Combatant.CurrentVitality+e.Combatant.Guard)+count-1)/count);
        careBudget=Math.Max(1,(allies.Values.Sum(a=>a.Combatant.MaxVitality)+4*count-1)/(4*count));
    }

    void Absorb(Guid target,int value)
    {
        int natural=Math.Min(initialGuard[target],value);
        initialGuard[target]-=natural;
        int left=value-natural;
        var entries=guard[target];
        while(left>0&&entries.TryDequeue(out var granted))
        {
            int amount=Math.Min(left,granted.Left);
            if(credit.TryGetValue(granted.Source,out var caster))caster.Work+=(decimal)amount/careBudget;
            left-=amount;
            if(granted.Left>amount)guard[target]=new(entries.Prepend((granted.Source,granted.Left-amount)));
        }
    }

    void Benefit(Guid target,bool defending)
    {
        foreach(var pair in support.Where(p=>p.Key.Target==target).ToArray())
        {
            bool veil=pair.Key.Key==CombatArts.VeilStatus;
            if(veil!=defending)continue;
            credit[pair.Value].Once("support/"+pair.Key.Key,veil?10:5);
            support.Remove(pair.Key);
        }
    }

    public void Observe(IReadOnlyList<TacticalCombatEventDto> events,TacticalCombatRuntimeDto current)
    {
        if(current.Id!=combatId)throw new ArgumentException("Combat différent.");
        foreach(var action in events)
        {
            credit.TryGetValue(action.ActorId,out var actor);
            if(actor!=null&&action.SkillKey is CombatArts.AnalyseSkill or ThomasTalents.Analyst)
            {
                var scanned=action.SkillKey==CombatArts.AnalyseSkill&&action.ThreatenedTargetIds is {Count:>0}
                    ? action.ThreatenedTargetIds : action.TargetId is Guid target?[target]:[];
                foreach(var id in scanned)
                    if(enemies.TryGetValue(id,out var enemy)&&analyzed.Add(enemy.Combatant.SourceDefinitionKey))
                        actor.Once("analysis/"+enemy.Combatant.SourceDefinitionKey,10);
            }
            if(actor!=null&&action.SkillKey==CombatArts.TelekinesisSkill&&action.RankChanges is {Count:>0})
                actor.Once("move",10);
            if(actor!=null&&action.SkillKey==CombatArts.SoothingSkill)
                actor.Once("soothe",10); // Engine permits only a wounded or afflicted target.
            foreach(var hit in action.Impacts)
            {
                if(hit.VitalityCapacityOnly||hit.Missed||hit.Dodged||hit.Effectiveness=="Immune")continue;
                var id=hit.CombatantId;
                bool ally=credit.ContainsKey(id);
                if(!ally&&!enemies.ContainsKey(id))continue;
                int damage=Math.Max(0,hit.VitalityDelta)+hit.GuardAbsorbed;
                if(ally)
                {
                    if(hit.GuardGranted>0)guard[id].Enqueue((action.ActorId,hit.GuardGranted));
                    if(hit.GuardAbsorbed>0)Absorb(id,hit.GuardAbsorbed);
                    if(hit.VitalityDelta<0)credit[id].Eligible=true;
                    if(damage>0)
                    {
                        Benefit(id,true);
                        if(action.AllyRedirects?.Any(r=>r.ProtectorId==id)==true)
                            credit[id].Once("intercept",10);
                    }
                }
                var sources=hit.PeriodicEffect?.SourceIds.Distinct().ToArray()??
                    [hit.DamageCredit?.SourceId??action.ActorId];
                foreach(var source in sources)
                {
                    if(!credit.TryGetValue(source,out var author))continue;
                    decimal useful=ally?Math.Max(0,-hit.VitalityDelta):damage;
                    if(useful<=0)continue;
                    author.Work+=useful/sources.Length/(ally?careBudget:attackBudget);
                    if(!ally)Benefit(source,false);
                }
                if(actor==null||hit.PeriodicEffect!=null)continue;
                foreach(var effect in hit.AppliedEffects??[])
                {
                    if(ally)support[(id,effect.Key)]=action.ActorId;
                    else if(effect.Key!=ThomasTalents.Analyzed)actor.Once("status/"+effect.Key,5);
                }
            }
        }
        foreach(var unit in current.Allies)
        {
            var c=unit.Combatant;
            if(credit.TryGetValue(c.Id,out var owner)&&c.CurrentVitality>0)owner.Eligible=true;
            foreach(var k in support.Keys.Where(k=>k.Target==c.Id&&!c.StatusEffects.Any(s=>s.Key==k.Key)).ToArray())
                support.Remove(k);
        }
    }

    public IReadOnlyList<ExperienceGain> Commit(JourneyExperience journey,string receipt,TacticalCombatRuntimeDto end)
        =>Resolve(journey,receipt,end,false);

    public IReadOnlyList<ExperienceGain> Preview(JourneyExperience journey,string receipt,TacticalCombatRuntimeDto end)
        =>Resolve(journey,receipt,end,true);

    IReadOnlyList<ExperienceGain> Resolve(JourneyExperience journey,string receipt,TacticalCombatRuntimeDto end,bool preview)
    {
        if(end.Id!=combatId||end.Status!="Completed")return [];
        var defeated=end.Enemies.Where(e=>e.Combatant.CurrentVitality<=0).Select(e=>e.Combatant.Id).ToHashSet();
        int amount=enemies.Where(p=>defeated.Contains(p.Key)).Sum(p=>
            rules.Enemy(p.Value.Combatant.SourceDefinitionKey,p.Value.Level??1,p.Value.Combatant.Rarity??"Common"));
        if(amount==0)return [];
        return journey.Victory(receipt,amount,credit.Where(p=>p.Value.Eligible).Select(p=>
            (allies[p.Key].Combatant.SourceDefinitionKey,
            Math.Min(rules.BonusLimit,(int)Math.Round(rules.BonusLimit*Math.Min(1m,p.Value.Work),
                MidpointRounding.AwayFromZero)+p.Value.Actions.Values.Sum()))),preview);
    }
}
