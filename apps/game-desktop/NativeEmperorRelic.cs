using Leds.Catalog.Domain.Items;

internal sealed partial class NativePrologueInventory
{
    internal const string RelicBattleReceipt="temple.emperor-ghost";
    internal bool RelicDefeated{get;private set;}
    internal bool RelicClaimed=>forestGear.Any(g=>g.DefinitionKey==NoOoluthEquipment.EmperorTrinket);
    internal bool RelicAvailable=>LibraryBooksRead==3&&!RelicClaimed&&!FernIntroComplete;
    internal void RecordRelicVictory(SideBattleSession session)
    {
        if(!RelicAvailable||RelicDefeated||session.View.Status!="Completed")throw new InvalidOperationException("Victoire de la breloque invalide.");
        CommitExperience(session,RelicBattleReceipt);RelicDefeated=true;
    }
    internal bool ClaimRelic()
    {
        if(!RelicAvailable||!RelicDefeated)return false;
        LastGains=Experience.DiscoverQuestPercentage(LibraryRelicQuest,4,Expedition);
        if(LastGains.Count!=Expedition.Length)throw new InvalidOperationException("Récompense de la breloque incohérente.");
        forestGear.Add(new(Guid.NewGuid(),NoOoluthEquipment.EmperorTrinket));
        LatestDiscovery=new("Trouver la breloque",4,LastGains,LibraryRelicQuest);
        return true;
    }
    static bool ValidRelicProgress(Snapshot s)
    {
        var count=(s.ForestEquipment??[]).Count(g=>g?.DefinitionKey==NoOoluthEquipment.EmperorTrinket);
        var receipts=s.Experience?.Receipts??[];
        var victory=receipts.Contains("win/"+RelicBattleReceipt,StringComparer.Ordinal);
        var reward=receipts.Contains("find/"+LibraryRelicQuest,StringComparer.Ordinal);
        return count<=1&&s.RelicDefeated==victory&&reward==(count==1)&&(!s.RelicDefeated||s.LibraryBooks==3)&&(!reward||s.RelicDefeated);
    }
}
