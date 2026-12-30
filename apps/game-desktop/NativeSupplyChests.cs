using Leds.GameEngine.Domain.Runs;

internal static class TempleChestLoot
{
    internal sealed record Reward(string Site,string Kind);
    internal sealed record Chest(string Room,string Id,string Place,Reward[] Rewards);
    internal static readonly Chest[] All=[
        new("lentilles","temple-chest-lentilles","Chambre des lentilles",[
            new("coffre-lentilles-herbe","herb"),new("coffre-lentilles-mana","mana")]),
        new("annexe-atelier","temple-chest-atelier","Atelier des sceaux",[
            new("coffre-atelier-pierre","blue")]),
        new("annexe-reserves","temple-chest-reserves","Réserves souterraines",[
            new("coffre-reserves-herbe-1","herb"),new("coffre-reserves-herbe-2","herb"),new("coffre-reserves-mana","mana")])
    ];
    internal static Chest? ForRoom(string room)=>All.FirstOrDefault(c=>c.Room==room);
    internal static Chest? ForSite(string? site)=>All.FirstOrDefault(c=>c.Rewards.Any(r=>r.Site==site));
    internal static bool IsSite(string? site)=>ForSite(site)!=null;
    internal static int SiteCount=>All.Sum(c=>c.Rewards.Length);
    internal static RunItem Create(string site)=>ForSite(site)!.Rewards.Single(r=>r.Site==site).Kind switch
    {
        "herb"=>ClearingEncounter.CreateHerb(),
        "mana"=>ExpeditionFinds.CreateManaHerb(),
        "blue"=>EngravedStones.CreateBlue(),
        _=>throw new InvalidDataException("Objet de coffre inconnu.")
    };
}

internal sealed partial class NativePrologueInventory
{
    internal bool SupplyChestOpened(string room)=>TempleChestLoot.ForRoom(room) is {} chest&&chest.Rewards.All(r=>Collected(r.Site));
    internal RunItem[] OpenSupplyChest(string room)
    {
        var chest=TempleChestLoot.ForRoom(room);
        if(!ArtsIntroduced||FernIntroComplete||chest==null||chest.Rewards.Any(r=>Collected(r.Site))||Experience.HasDiscovery(chest.Id))return [];
        var contents=chest.Rewards.Select(r=>(r.Site,Item:CreatePickup(new(r.Site,Guid.NewGuid(),DateTime.UtcNow)))).ToArray();
        if(!AwardQuestXp(chest.Id,"Coffre découvert",1))return [];
        foreach(var gift in contents)collected.Add(gift.Site,gift.Item);
        return contents.Select(c=>c.Item).ToArray();
    }
    static bool ValidSupplyChests(Snapshot snapshot)
    {
        var records=snapshot.Pickups??[];
        var receipts=snapshot.Experience?.Receipts??[];
        return TempleChestLoot.All.All(c=>
        {
            bool opened=receipts.Contains("find/"+c.Id,StringComparer.Ordinal);
            int items=records.Count(p=>p!=null&&c.Rewards.Any(r=>r.Site==p.Site));
            return items==(opened?c.Rewards.Length:0)&&(!opened||snapshot.ArtsIntroduced);
        });
    }
}
