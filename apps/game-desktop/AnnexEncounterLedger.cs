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
    internal static bool Eligible(string key)=>CampaignEncounterPopulation.Annex(key)!=null;
    internal Room? Read(string key)=>rooms.GetValueOrDefault(key);
    internal static bool Pending(Room? room)=>room!=null&&CampaignEncounterPopulation.Annex(room.Key)?.Meter.Pending(room.Steps,room.Distance)==true;
    internal bool EncounterPending(string key)=>Pending(Read(key));
    Room New(string key,int completed,int level)
    {
        var profile=CampaignEncounterPopulation.Annex(key)??throw new ArgumentException(key);
        string main=profile.Main;
        // The first chamber encounter is a single creature to teach its
        // mechanic; every encounter uses the established rarity roll.
        int n=completed==0?1:Random.Shared.Next(1,3);
        Enemy Spawn(string species)
        {
            var definition=CampaignEnemyCatalog.Find(species)??throw new InvalidDataException("Espèce inconnue : "+species);
            if(!definition.Variants)return new(species,0,"Common");
            int rank=Math.Clamp(level+Random.Shared.Next(-1,2),1,2);
            return new(species,rank==1?0:Random.Shared.Next(1,4),
                CombatEncounterRarity.Grade((decimal)Random.Shared.NextDouble()));
        }
        var enemies=new Enemy[n];enemies[0]=Spawn(main);
        if(n==2)enemies[1]=Spawn(profile.Population[Random.Shared.Next(profile.Population.Length)]);
        return new(key,profile.Meter.Draw(Random.Shared.Next),0,completed,enemies);
    }
    internal bool Observe(string key,float distance,int level)
    {
        if(!Eligible(key)||distance<=0)return false;
        if(!float.IsFinite(distance))throw new ArgumentException(nameof(distance));
        var state=Read(key)??New(key,0,level);
        if(!Pending(state))rooms[key]=state with{Distance=CampaignEncounterPopulation.Annex(key)!.Meter.Advance(state.Steps,state.Distance,distance)};
        return EncounterPending(key);
    }
    internal void Complete(string key,int level)
    {
        var state=Read(key);
        if(!Pending(state))throw new InvalidOperationException("Rencontre non déclenchée.");
        rooms[key]=New(key,checked(state!.Completed+1),level);
    }
    internal void Escape(string key)
    {
        var state=Read(key);
        if(!Pending(state))throw new InvalidOperationException("Rencontre non déclenchée.");
        rooms[key]=state! with {Steps=CampaignEncounterPopulation.Annex(key)!.Meter.Draw(Random.Shared.Next),Distance=0};
    }
    internal Room[] Export()=>rooms.Values.OrderBy(r=>r.Key,StringComparer.Ordinal).ToArray();
    internal static bool Valid(Room[]? states)
    {
        if(states==null)return true;
        return states.Length<=CampaignEncounterPopulation.AnnexCount&&states.All(s=>s!=null&&CampaignEncounterPopulation.Annex(s.Key) is {} profile&&profile.Meter.Valid(s.Steps,s.Distance)&&s.Completed>=0&&s.Completed<int.MaxValue&&
            s.Enemies is {Length:>=1 and <=2}&&s.Enemies.All(e=>e!=null&&(s.Key=="annexe-faille-nord"?profile.Population.Contains(e.Species):AnnexEnemySkills.IsSpecies(e.Species))&&CampaignEnemyCatalog.Find(e.Species) is {} enemy&&
                (enemy.Variants?e.Branch is >=0 and <=3&&e.Rarity is "Common" or "Uncommon" or "Rare" or "Epic" or "Legendary" or "Chromatic":
                    e.Branch==0&&e.Rarity=="Common")))&&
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
