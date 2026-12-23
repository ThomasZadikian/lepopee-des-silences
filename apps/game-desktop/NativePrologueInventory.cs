using Leds.GameEngine.Domain.Runs;
using Leds.Player.Domain.Players;

// The prologue's local checkpoint preserves actual item instances and player resources.
// Palace campaign rewards remain outside this small scripted path.
internal sealed class NativePrologueInventory
{
    internal const string TrinketKey="item.intro.camp-trinket";
    internal static readonly string[] CrystalSites=["cristal-tente","cristal-sentier"];
    internal static readonly string[] HerbSites=["herbe-ouest","herbe-sud","herbe-est"];
    internal sealed record PickupRecord(string Site,Guid ItemId,DateTime CreatedAtUtc,bool Consumed=false);
    internal sealed record Snapshot(int Vitality,int Mana,PickupRecord[] Pickups);
    readonly Dictionary<string,RunItem> collected=new(StringComparer.Ordinal);
    readonly PlayerRuntimeState player;
    static PlayerCharacterStatBlock Stats=>PlayerCharacterStatBlock.CreateDefaultPorteur();
    internal int Vitality=>player.CurrentVitality;
    internal int Mana=>player.Mana;
    internal int MaxVitality=>player.MaxVitality;
    internal IEnumerable<RunItem> Items=>collected.Values.Where(i=>i.Quantity>0);
    internal int Count(string key)=>Items.Where(i=>i.DefinitionKey==key).Sum(i=>i.Quantity);
    internal bool Collected(string site)=>collected.ContainsKey(site);
    internal static bool IsSite(string? site)=>CrystalSites.Contains(site)||HerbSites.Contains(site);

    internal NativePrologueInventory(int? vitality=null,int? mana=null)
    {
        var stats=Stats;
        player=PlayerRuntimeState.Create(stats.MaxVitality,[],currentVitality:vitality??stats.MaxVitality,
            mana:mana??stats.Mana,maxMana:stats.Mana);
    }

    static RunItem Definition(string site)=>HerbSites.Contains(site)?ClearingEncounter.CreateHerb():
        RunItem.Create(TrinketKey,"Babiole du camp","Un petit objet trouvé dans le camp.",RunItemType.Passive,
            RunItemRarity.Common,1,RunItemEffectType.None,0,isUsableInCombat:false,isUsableOutsideCombat:false);

    static RunItem CreatePickup(PickupRecord record)
    {
        var definition=Definition(record.Site);
        var item=RunItem.Rehydrate(new(record.ItemId),definition.DefinitionKey,definition.DisplayName,
            definition.Description,definition.Type,definition.Rarity,1,definition.EffectType,definition.EffectAmount,
            record.CreatedAtUtc,isUsableInCombat:definition.IsUsableInCombat,isUsableOutsideCombat:definition.IsUsableOutsideCombat,
            tacticalRange:definition.TacticalRange,origin:new RunItemOrigin(RunItemOriginKind.Exploration,"Camp des fouilles"));
        if(record.Consumed)item.ConsumeOne();
        return item;
    }

    internal RunItem? Collect(string site)
    {
        if(!IsSite(site)||Collected(site))return null;
        var item=CreatePickup(new PickupRecord(site,Guid.NewGuid(),DateTime.UtcNow));
        collected.Add(site,item);return item;
    }

    internal bool CanUseHerb=>Vitality<MaxVitality&&Items.Any(i=>i.DefinitionKey==ClearingEncounter.HerbKey&&i.IsUsableOutsideCombat);
    internal int UseHerb()
    {
        if(!CanUseHerb)return 0;
        var item=Items.First(i=>i.DefinitionKey==ClearingEncounter.HerbKey&&i.IsUsableOutsideCombat);
        int before=Vitality;
        player.Heal(item.EffectAmount);item.ConsumeOne();
        return Vitality-before;
    }

    internal Snapshot Export()=>new(Vitality,Mana,collected.OrderBy(p=>p.Key,StringComparer.Ordinal)
        .Select(p=>new PickupRecord(p.Key,p.Value.Id.Value,p.Value.CreatedAtUtc,p.Value.Quantity==0)).ToArray());

    internal static bool Valid(Snapshot? snapshot)
    {
        if(snapshot is null)return true; // legacy save
        var stats=Stats;
        return snapshot.Vitality>0&&snapshot.Vitality<=stats.MaxVitality&&snapshot.Mana>=0&&snapshot.Mana<=stats.Mana&&
            snapshot.Pickups is {Length:<=5}&&snapshot.Pickups.All(p=>p!=null&&IsSite(p.Site)&&p.ItemId!=Guid.Empty&&
                (!p.Consumed||HerbSites.Contains(p.Site)))&&
            snapshot.Pickups.Select(p=>p.Site).Distinct(StringComparer.Ordinal).Count()==snapshot.Pickups.Length&&
            snapshot.Pickups.Select(p=>p.ItemId).Distinct().Count()==snapshot.Pickups.Length;
    }

    internal static NativePrologueInventory Restore(Snapshot? snapshot)
    {
        if(!Valid(snapshot))throw new InvalidDataException("Inventaire du prologue incompatible.");
        var inventory=new NativePrologueInventory(snapshot?.Vitality,snapshot?.Mana);
        foreach(var record in snapshot?.Pickups??[])inventory.collected.Add(record.Site,CreatePickup(record));
        return inventory;
    }

    internal static bool Equivalent(Snapshot? a,Snapshot? b)=>a is null||b is null?a is null&&b is null:
        a.Vitality==b.Vitality&&a.Mana==b.Mana&&a.Pickups.SequenceEqual(b.Pickups);
}
