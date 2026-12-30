using Leds.GameEngine.Domain.Runs;

internal static class TempleChestLoot
{
    internal sealed record Reward(string Site,string ItemKey);
    internal sealed record Chest(string Room,string Id,string Place,Reward[] Rewards)
    {
        internal CampaignReward Bundle=>new(Id,"Coffre découvert",1,Rewards.Select(r=>r.Site).ToArray(),[]);
    }
    internal static readonly Chest[] All=[
        new("lentilles","temple-chest-lentilles","Chambre des lentilles",[
            new("coffre-lentilles-herbe",ClearingEncounter.HerbKey),new("coffre-lentilles-mana",ExpeditionFinds.ManaHerbKey)]),
        new("annexe-atelier","temple-chest-atelier","Atelier des sceaux",[
            new("coffre-atelier-pierre",EngravedStones.BlueKey)]),
        new("annexe-faille-nord","faille-chest-north","Grotte des lueurs",[new("faille-nord-coffre-pierre",EngravedStones.BlueKey)]),
        new("annexe-reserves","temple-chest-reserves","Réserves souterraines",[
            new("coffre-reserves-herbe-1",ClearingEncounter.HerbKey),new("coffre-reserves-herbe-2",ClearingEncounter.HerbKey),new("coffre-reserves-mana",ExpeditionFinds.ManaHerbKey)])
    ];
    internal static Chest? ForRoom(string room)=>All.FirstOrDefault(c=>c.Room==room);

}

internal sealed partial class NativePrologueInventory
{
    internal bool SupplyChestOpened(string room)=>TempleChestLoot.ForRoom(room) is {} chest&&chest.Rewards.All(r=>Collected(r.Site));
    internal RunItem[] OpenSupplyChest(string room)
    {
        var chest=TempleChestLoot.ForRoom(room);
        if(chest==null||!ArtsIntroduced||FernIntroComplete!=(TempleAnnexLinks.Find(room)?.Parent=="faille")||chest.Rewards.Any(r=>Collected(r.Site))||Experience.HasDiscovery(chest.Id))return [];
        return ClaimReward(chest.Bundle,out var items)?items:[];
    }
    static bool ValidSupplyChests(Snapshot snapshot)
    {
        var records=snapshot.Pickups??[];
        var receipts=snapshot.Experience?.Receipts??[];
        return TempleChestLoot.All.All(c=>
        {
            bool opened=receipts.Contains("find/"+c.Id,StringComparer.Ordinal);
            int items=records.Count(p=>p!=null&&c.Rewards.Any(r=>r.Site==p.Site));
            return items==(opened?c.Rewards.Length:0)&&(!opened||snapshot.ArtsIntroduced&&(TempleAnnexLinks.Find(c.Room)?.Parent!="faille"||snapshot.FernIntroComplete));
        });
    }
}
