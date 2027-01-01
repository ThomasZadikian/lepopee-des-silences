using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;

namespace Leds.GameEngine.Application.Progression;

public enum DiscoveryKind { Veil, Lore, Puzzle, SeasonalSecret, Exceptional, Quest, Observation }

/// <summary>Campaign balance. Neither the XP bar nor banked points are combat levels.</summary>
public sealed class ExperienceRules
{
    public static ExperienceRules Introduction { get; } = new([1000,2000,3500,5500,8000,11000,15000,20000],
        CampaignEnemyCatalog.ScaledExperience);
    public const int AlexQuest = 100;
    public static DiscoveryKind BasinKind(string id)=>id switch
    {
        "basin-night-nursery" or "basin-night-moths" or "basin-dark-observation"=>DiscoveryKind.SeasonalSecret,
        _=>DiscoveryKind.Lore
    };
    public IReadOnlyList<int> Costs { get; }
    readonly Dictionary<string,int> species;
    readonly Dictionary<string,decimal> rarity;
    readonly int[] percentages;
    public decimal LevelStep { get; }
    public int BonusLimit { get; }

    public ExperienceRules(int[] costs, IReadOnlyDictionary<string,int> bases, decimal levelStep=.15m,
        IReadOnlyDictionary<string,decimal>? factors=null, int[]? discoveryPercent=null, int bonusLimit=30)
    {
        Costs=Array.AsReadOnly(costs.ToArray());
        species=new(bases,StringComparer.Ordinal);
        rarity=new(factors??new Dictionary<string,decimal>
        {
            ["Common"]=1m, ["Uncommon"]=1.25m, ["Rare"]=1.75m, ["Epic"]=2.25m,
            ["Legendary"]=2.75m, ["Chromatic"]=3.25m
        },StringComparer.OrdinalIgnoreCase);
        percentages=discoveryPercent?.ToArray()??[1,2,3,4,5];
        if(costs.Length==0||costs.Any(n=>n<=0)||levelStep<0||bonusLimit is <0 or >100||
           percentages.Length!=5||percentages.Any(p=>p is <=0 or >100)||
           species.Values.Any(n=>n<=0)||rarity.Values.Any(f=>f<=0))
            throw new ArgumentException("Courbe ou récompenses invalides.");
        LevelStep=levelStep;BonusLimit=bonusLimit;
    }

    static int Round(decimal amount)=>checked((int)Math.Round(amount,MidpointRounding.AwayFromZero));
    public int Enemy(string key,int level,string grade)
    {
        if(CampaignEnemyCatalog.TryFixedExperience(key,out var fixedAmount))return fixedAmount;
        if(level<1||!species.TryGetValue(key,out var value)||!rarity.TryGetValue(grade,out var factor))
            throw new ArgumentException($"Profil d’expérience inconnu · {key} {level} {grade}");
        return Round(value*(1+LevelStep*(level-1))*factor);
    }
    public int Victory(int amount,int bonus)=>Round(amount*(100m+Math.Clamp(bonus,0,BonusLimit))/100m);
    public decimal? Percentage(DiscoveryKind kind)=>kind switch
    {
        DiscoveryKind.Quest=>null,
        DiscoveryKind.Observation=>.5m,
        _=>percentages[(int)kind]
    };
    public int Discovery(int completed,DiscoveryKind kind,int quest)
    {
        if(kind==DiscoveryKind.Quest)return quest>0?quest:throw new ArgumentOutOfRangeException(nameof(quest));
        // At the last configured threshold keep earning against the last known cost.
        int amount=Round(Costs[Math.Min(completed,Costs.Count-1)]*Percentage(kind)!.Value/100);
        return kind==DiscoveryKind.Observation?Math.Max(1,amount):amount;
    }
}

public sealed record JourneyHero(string Owner,long Total,int Completed,long Remainder,int Available,string[] Talents);
public sealed record JourneySnapshot(int Version,JourneyHero[] Heroes,string[] Receipts);
public sealed record ExperienceGain(string Owner,int Amount,int BonusPercent,JourneyHero Before,JourneyHero After,
    int? PreviousCost,int? NextCost,int BaseAmount);
public sealed record TalentPlan(JourneyHero Hero,int Level,HeroTalentNode[] Learned,HeroTalentSlot[] Choices);

/// <summary>One ledger per story save. An award and its receipt are committed as one operation.</summary>
public sealed class JourneyExperience
{
    readonly ExperienceRules rules;
    readonly Dictionary<string,JourneyHero> party=new(StringComparer.Ordinal);
    readonly HashSet<string> receipts=new(StringComparer.Ordinal);
    public JourneyExperience(ExperienceRules? balance=null)=>rules=balance??ExperienceRules.Introduction;
    public int? NextCost(string key)
    {
        return Cost(Read(key));
    }
    int? Cost(JourneyHero hero)
    {
        int n=hero.Completed;
        return n<rules.Costs.Count?rules.Costs[n]:null;
    }
    static string Owner(string key)=>CharacterArts.IsEligible(key)?CharacterArts.CanonicalOwner(key):
        throw new ArgumentException("Personnage inconnu.",nameof(key));
    static JourneyHero Copy(JourneyHero hero)=>hero with {Talents=hero.Talents.ToArray()};
    public JourneyHero Read(string key)
    {
        var owner=Owner(key);
        return party.TryGetValue(owner,out var hero)?Copy(hero):new(owner,0,0,0,0,[]);
    }

    JourneyHero Build(string key,long total,IReadOnlyCollection<string> requested)
    {
        var tree=HeroTalentTrees.For(key)??throw new ArgumentException("Arbre absent.");
        var selected=tree.ValidateSelection(requested).ToArray();
        // The classic final is granted automatically and never costs a second point.
        int spent=selected.Count(k=>k!=tree.Capstone?.Key);
        long remainder=total;int n=0;
        while(n<rules.Costs.Count&&remainder>=rules.Costs[n])remainder-=rules.Costs[n++];
        if(spent>n)throw new ConflictException("Points de talent insuffisants.");
        return new(key,total,n,remainder,n-spent,selected);
    }

    public decimal? DiscoveryPercent(DiscoveryKind kind)=>rules.Percentage(kind);
    public bool HasDiscovery(string id)=>receipts.Contains("find/"+id);
    /// <summary>A unique authored quest pays a percentage of each recipient's current threshold.</summary>
    public IReadOnlyList<ExperienceGain> DiscoverQuestPercentage(string id,int percent,IEnumerable<string> present)
    {
        if(percent is <=0 or >100)throw new ArgumentOutOfRangeException(nameof(percent));
        return Award("find/",id,present.Select(Owner).Distinct().Select(k=>
        {
            int cost=rules.Costs[Math.Min(Read(k).Completed,rules.Costs.Count-1)];
            int amount=(int)Math.Round(cost*(decimal)percent/100,MidpointRounding.AwayFromZero);
            return (k,Math.Max(1,amount),0);
        }));
    }

    public TalentPlan PlanTalents(string key,IReadOnlyCollection<string>? draft=null)
    {
        var current=Read(key);
        var hero=draft==null?current:Build(current.Owner,current.Total,draft);
        var tree=HeroTalentTrees.For(hero.Owner)!;
        var rings=tree.Rings;
        var slots=rings.SelectMany(r=>r).ToArray();
        var learned=slots.Where(s=>hero.Talents.Contains(s.Talent.Key)).Select(s=>s.Talent).ToList();
        var rank=learned.Count;
        bool final=tree.Capstone!=null&&hero.Talents.Contains(tree.Capstone.Key);
        if(final)learned.Add(tree.Capstone!);
        HeroTalentSlot[] choices=[];
        if(rank<rings.Count)choices=rings[rank].Where(s=>s.Requires.All(hero.Talents.Contains)).ToArray();
        else if(final&&tree.Heroic!=null)
        {
            foreach(var node in new[]{tree.Heroic}.Concat(tree.HeroicContinuation??[]))
            {
                if(!hero.Talents.Contains(node.Key)){choices=[new(node,"Héroïque",[])];break;}
                learned.Add(node);
            }
        }
        var progression=new Domain.Combats.CombatTalentProgression(rings.Count,rank,final,learned.Count-rank-(final?1:0));
        return new(hero,progression.Level,learned.ToArray(),choices);
    }

    public void SelectTalents(string key,IReadOnlyCollection<string> requested,bool inCombat)
    {
        if(inCombat)throw new ConflictException("Les talents se changent hors combat.");
        var prior=Read(key);
        party[prior.Owner]=Build(prior.Owner,prior.Total,requested);
    }

    public IReadOnlyList<ExperienceGain> Discover(string id,DiscoveryKind kind,IEnumerable<string> present,int quest=0)
        =>Award("find/",id,present.Select(Owner).Distinct().Select(k=>
            (k,rules.Discovery(Read(k).Completed,kind,quest),0)));

    internal IReadOnlyList<ExperienceGain> Victory(string id,int amount,IEnumerable<(string Owner,int Bonus)> participants,bool preview)
        =>Award("win/",id,participants.Select(p=>(Owner(p.Owner),rules.Victory(amount,p.Bonus),p.Bonus)),preview,amount);

    IReadOnlyList<ExperienceGain> Award(string prefix,string id,IEnumerable<(string Owner,int Amount,int Bonus)> awards,bool preview=false,int baseAmount=0)
    {
        if(string.IsNullOrWhiteSpace(id)||id.Length>180)throw new ArgumentException("Identifiant de récompense invalide.");
        if(receipts.Contains(prefix+id))return [];
        var gains=new List<ExperienceGain>();
        foreach(var (key,amount,bonus) in awards)
        {
            if(amount<=0||gains.Any(g=>g.Owner==key))throw new ArgumentException("Récompense invalide.");
            var before=Read(key);
            var after=Build(before.Owner,checked(before.Total+amount),before.Talents);
            gains.Add(new(key,amount,bonus,before,after,Cost(before),Cost(after),baseAmount));
        }
        if(gains.Count==0||preview)return gains;
        foreach(var gain in gains)party[gain.Owner]=Copy(gain.After);
        receipts.Add(prefix+id);
        return gains;
    }

    public JourneySnapshot? Export()=>party.Count==0?null:new(1,party.Values.OrderBy(h=>h.Owner,StringComparer.Ordinal)
        .Select(Copy).ToArray(),receipts.Order(StringComparer.Ordinal).ToArray());

    public static JourneyExperience Restore(JourneySnapshot? data,ExperienceRules? balance=null)
    {
        var result=new JourneyExperience(balance);
        if(data==null)return result;
        if(data.Version!=1||data.Heroes is not {Length:>0 and <=4}||data.Receipts==null)
            throw new InvalidDataException("Progression invalide.");
        foreach(var h in data.Heroes)
        {
            if(h==null||string.IsNullOrEmpty(h.Owner)||!CharacterArts.IsEligible(h.Owner)||Owner(h.Owner)!=h.Owner||
                h.Total<0||h.Talents==null||result.party.ContainsKey(h.Owner))throw new InvalidDataException("Personnage invalide.");
            JourneyHero restored;
            bool legacySatyr=h.Owner=="character.thomas"&&h.Talents.Length>0&&h.Talents.All(key=>
                key==ThomasTalents.Final||Enumerable.Range(1,3).Any(branch=>Enumerable.Range(1,5).Any(rank=>key==ThomasTalents.Node(branch,rank))));
            bool retiredEffroi=h.Talents.Any(PorteurFireTalents.IsRetiredTalent);
            bool retiredRupture=h.Talents.Any(PorteurEarthTalents.IsRetiredTalent);
            bool legacyPorteur=h.Owner=="character.player.self"&&(retiredEffroi||retiredRupture||h.Talents.Any(PorteurWindTalents.IsRetiredTalent));
            bool retiredMinaEarth=h.Talents.Any(MinaEarthTalents.IsRetiredTalent);
            bool retiredMinaWind=h.Talents.Any(MinaWindTalents.IsRetiredTalent);
            bool legacyMina=h.Owner=="character.mina"&&(retiredMinaEarth||retiredMinaWind||h.Talents.Any(MinaDarkTalents.IsRetiredTalent));
            bool retiredManeLight=h.Talents.Any(HizumiLightTalents.IsRetiredTalent);
            bool retiredManeWater=h.Talents.Any(HizumiWaterTalents.IsRetiredTalent);
            bool legacyMane=h.Owner=="character.mane"&&(retiredManeLight||retiredManeWater||h.Talents.Any(ManeTalents.IsRetiredUnionTalent));
            bool retiredEndgame=h.Talents.Any(key=>HeroTalentTrees.IsRetiredEndgame(h.Owner,key));
            string[] requested=h.Talents;
            if(retiredEndgame&&!legacySatyr&&!legacyPorteur&&!legacyMina&&!legacyMane)
            {
                try
                {
                    var archive=HeroTalentTrees.BeforeEndgameRetirement(h.Owner)??throw new ConflictException("Talent final inconnu.");
                    if(!archive.ValidateSelection(h.Talents).SequenceEqual(h.Talents))throw new ConflictException("Ordre des talents invalide.");
                }
                catch(ConflictException ex){throw new InvalidDataException("Anciens talents finaux ou héroïques invalides.",ex);}
            }
            if(legacyMane)
            {
                try{(retiredManeLight?HeroTalentTrees.LegacyMane:retiredManeWater?HeroTalentTrees.ManeBeforeWater:HeroTalentTrees.ManeBeforeGods).ValidateSelection(h.Talents);}
                catch(ConflictException ex){throw new InvalidDataException("Anciens talents de Hizumi invalides.",ex);}
                requested=h.Talents.TakeWhile(key=>!HizumiLightTalents.IsRetiredTalent(key)&&!HizumiWaterTalents.IsRetiredTalent(key)&&!ManeTalents.IsRetiredUnionTalent(key)).ToArray();
            }
            if(legacyMina)
            {
                try{(retiredMinaEarth?HeroTalentTrees.LegacyMina:retiredMinaWind?HeroTalentTrees.MinaBeforeWind:HeroTalentTrees.MinaBeforeDark).ValidateSelection(h.Talents);}
                catch(ConflictException ex){throw new InvalidDataException("Anciens talents de Mina invalides.",ex);}
                requested=h.Talents.TakeWhile(key=>!MinaEarthTalents.IsRetiredTalent(key)&&!MinaWindTalents.IsRetiredTalent(key)&&!MinaDarkTalents.IsRetiredTalent(key)).ToArray();
            }
            if(legacyPorteur)
            {
                try{(retiredEffroi?HeroTalentTrees.LegacyPorteur:retiredRupture?HeroTalentTrees.PorteurBeforeEarth:HeroTalentTrees.PorteurBeforeWind).ValidateSelection(h.Talents);}
                catch(ConflictException ex){throw new InvalidDataException("Anciens talents invalides.",ex);}
                // Refund the retired choice and all subsequent ranks; earlier valid choices remain.
                requested=h.Talents.TakeWhile(key=>!PorteurFireTalents.IsRetiredTalent(key)&&!PorteurEarthTalents.IsRetiredTalent(key)&&!PorteurWindTalents.IsRetiredTalent(key)).ToArray();
            }
            requested=HeroTalentTrees.CurrentSelection(h.Owner,requested).ToArray();
            try{restored=result.Build(h.Owner,h.Total,legacySatyr?[]:requested);}
            catch(ConflictException ex){throw new InvalidDataException("Talents invalides.",ex);}
            if(restored.Completed!=h.Completed||restored.Remainder!=h.Remainder||
                (!legacySatyr&&!legacyPorteur&&!legacyMina&&!legacyMane&&!retiredEndgame&&(restored.Available!=h.Available||!restored.Talents.SequenceEqual(h.Talents)))||
                (retiredEndgame&&!legacySatyr&&!legacyPorteur&&!legacyMina&&!legacyMane&&(h.Available<0||
                    h.Available+h.Talents.Count(k=>k!=HeroTalentTrees.BeforeEndgameRetirement(h.Owner)?.Capstone?.Key)!=restored.Available+restored.Talents.Length))||
                (legacyPorteur&&(h.Available<0||h.Available+h.Talents.Count(k=>k!=HeroTalentTrees.LegacyPorteur.Capstone?.Key)!=restored.Available+restored.Talents.Count(k=>k!=HeroTalentTrees.LegacyPorteur.Capstone?.Key)))||
                (legacyMina&&(h.Available<0||h.Available+h.Talents.Count(k=>k!="mina.final")!=restored.Available+restored.Talents.Count(k=>k!="mina.final")))||
                (legacyMane&&(h.Available<0||h.Available+h.Talents.Count(k=>k!=ManeTalents.Final)!=restored.Available+restored.Talents.Count(k=>k!=ManeTalents.Final)))||
                (legacySatyr&&(h.Available<0||h.Available+h.Talents.Count(k=>k!=ThomasTalents.Final)!=restored.Available||h.Talents.Distinct().Count()!=h.Talents.Length)))throw new InvalidDataException("Solde d’expérience incohérent.");
            result.party.Add(h.Owner,restored);
        }
        foreach(var id in data.Receipts)
            if(id==null||id.Length>185||!(id.StartsWith("find/",StringComparison.Ordinal)&&id.Length>5||
                id.StartsWith("win/",StringComparison.Ordinal)&&id.Length>4)||!result.receipts.Add(id))
                throw new InvalidDataException("Récompense invalide ou dupliquée.");
        return result;
    }

    public static bool Valid(JourneySnapshot? data)
    {
        try{Restore(data);return true;}catch(InvalidDataException){return false;}
    }
    public static bool Equivalent(JourneySnapshot? a,JourneySnapshot? b)=>a==null||b==null?a==b:
        a.Version==b.Version&&a.Receipts.SequenceEqual(b.Receipts)&&a.Heroes.Length==b.Heroes.Length&&
        a.Heroes.Zip(b.Heroes).All(p=>p.First.Talents.SequenceEqual(p.Second.Talents)&&
            p.First with {Talents=p.Second.Talents}==p.Second);
}
