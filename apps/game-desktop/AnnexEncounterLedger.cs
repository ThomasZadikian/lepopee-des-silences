using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

// One independent distance and fixed upcoming roster per upper annex.
// Walking in another scene cannot consume it or reroll a pending attempt.
internal sealed class AnnexEncounterLedger
{
    internal const float UnitsPerStep=FolieEncounterMeter.UnitsPerStep;
    internal sealed record Enemy(string Species,int Branch,string Rarity);
    internal sealed record Room(string Key,int Steps,float Distance,int Completed,Enemy[] Enemies);
    readonly Dictionary<string,Room> rooms=new(StringComparer.Ordinal);
    internal static bool Eligible(string key)=>key is "annexe-bibliotheque" or "annexe-quartiers" or "annexe-culte";
    internal Room? Read(string key)=>rooms.GetValueOrDefault(key);
    internal static bool Pending(Room? room)=>room!=null&&room.Distance>=room.Steps*UnitsPerStep;
    internal bool EncounterPending(string key)=>Pending(Read(key));
    static string Main(string key)=>key switch{"annexe-bibliotheque"=>AnnexEnemySkills.Porcelain,"annexe-quartiers"=>AnnexEnemySkills.Mue,"annexe-culte"=>AnnexEnemySkills.Lithophage,_=>throw new ArgumentException(key)};
    Room New(string key,int completed,int level)
    {
        var main=Main(key);
        string other=main==AnnexEnemySkills.Mue?AnnexEnemySkills.Porcelain:AnnexEnemySkills.Mue;
        // The first chamber encounter is a single creature to teach its
        // mechanic; every encounter uses the established rarity roll.
        int n=completed==0?1:Random.Shared.Next(1,3);
        Enemy Spawn(string species)
        {
            int rank=Math.Clamp(level+Random.Shared.Next(-1,2),1,2);
            return new(species,rank==1?0:Random.Shared.Next(1,4),
                CombatEncounterRarity.Grade((decimal)Random.Shared.NextDouble()));
        }
        var enemies=new Enemy[n];enemies[0]=Spawn(main);
        if(n==2)enemies[1]=Spawn(key=="annexe-bibliotheque"?new[]{main,other,AnnexEnemySkills.Lithophage}[Random.Shared.Next(3)]:Random.Shared.Next(2)==0?main:other);
        return new(key,Random.Shared.Next(45,66),0,completed,enemies);
    }
    internal bool Observe(string key,float distance,int level)
    {
        if(!Eligible(key)||distance<=0)return false;
        if(!float.IsFinite(distance))throw new ArgumentException(nameof(distance));
        var state=Read(key)??New(key,0,level);
        if(!Pending(state))rooms[key]=state with{Distance=Math.Min(state.Steps*UnitsPerStep,state.Distance+distance)};
        return EncounterPending(key);
    }
    internal void Complete(string key,int level)
    {
        var state=Read(key);
        if(!Pending(state))throw new InvalidOperationException("Rencontre non déclenchée.");
        rooms[key]=New(key,checked(state!.Completed+1),level);
    }
    internal Room[] Export()=>rooms.Values.OrderBy(r=>r.Key,StringComparer.Ordinal).ToArray();
    internal static bool Valid(Room[]? states)
    {
        if(states==null)return true;
        return states.Length<=3&&states.All(s=>s!=null&&Eligible(s.Key)&&s.Steps is >=45 and <=65&&
            float.IsFinite(s.Distance)&&s.Distance>=0&&s.Distance<=s.Steps*UnitsPerStep&&s.Completed>=0&&s.Completed<int.MaxValue&&
            s.Enemies is {Length:>=1 and <=2}&&s.Enemies.All(e=>e!=null&&AnnexEnemySkills.IsSpecies(e.Species)&&e.Branch is >=0 and <=3&&
                e.Rarity is "Common" or "Uncommon" or "Rare" or "Epic" or "Legendary" or "Chromatic"))&&
            states.Select(s=>s.Key).Distinct().Count()==states.Length&&states.Count(Pending)<=1;
    }
    internal void Restore(Room[]? states)
    {
        if(!Valid(states))throw new InvalidDataException("Rencontres des annexes incompatibles.");
        rooms.Clear();
        foreach(var s in states??[])rooms[s.Key]=s;
    }
    internal static bool Equivalent(Room[]? a,Room[]? b)=>
        (a??[]).OrderBy(s=>s.Key).Zip((b??[]).OrderBy(s=>s.Key),(x,y)=>x.Key==y.Key&&x.Steps==y.Steps&&x.Distance==y.Distance&&x.Completed==y.Completed&&x.Enemies.SequenceEqual(y.Enemies)).All(eq=>eq)
        &&(a?.Length??0)==(b?.Length??0);
    internal static int PartyLevel(NativePrologueInventory inventory)=>new[]{"porteur","mina","thomas","mane"}.Max(k=>inventory.Experience.PlanTalents(k).Level);
    internal static string Receipt(Room room)=>room.Key+"."+checked(room.Completed+1);
}
