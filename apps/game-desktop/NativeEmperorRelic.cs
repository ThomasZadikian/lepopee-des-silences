using Leds.Catalog.Domain.Items;

internal sealed partial class NativePrologueInventory
{
    internal const string RelicBattleReceipt="temple.emperor-ghost";
    internal bool RelicDefeated{get;private set;}
    internal bool RelicWarningSeen{get;private set;}
    internal bool ObserveRelicWarning()
    {
        if(!RelicAvailable||RelicDefeated||RelicWarningSeen)return false;
        RelicWarningSeen=true;return true;
    }
    internal bool RelicClaimed=>forestGear.Any(g=>g.DefinitionKey==NoOoluthEquipment.EmperorTrinket);
    internal bool RelicAvailable=>CampaignQuestGoals.Library.Satisfied(this)&&!RelicClaimed&&!FernIntroComplete;
    internal void MarkRelicVictory(SideBattleSession session)
    {
        if(!RelicAvailable||RelicDefeated||session.View.Status!="Completed"||Experience.Export()?.Receipts.Contains("win/"+RelicBattleReceipt)!=true)throw new InvalidOperationException("Victoire de la breloque invalide.");
        RelicDefeated=true;
    }
    internal bool ClaimRelic()
    {
        if(!RelicAvailable||!RelicDefeated)return false;
        return ClaimReward(CampaignRewards.Relic);
    }
    static bool ValidRelicProgress(Snapshot s)
    {
        var count=(s.ForestEquipment??[]).Count(g=>g?.DefinitionKey==NoOoluthEquipment.EmperorTrinket);
        var receipts=s.Experience?.Receipts??[];
        var victory=receipts.Contains("win/"+RelicBattleReceipt,StringComparer.Ordinal);
        var reward=receipts.Contains("find/"+LibraryRelicQuest,StringComparer.Ordinal);
        return count<=CampaignRewards.Relic.Gear.Single().Count&&s.RelicDefeated==victory&&reward==(count==1)&&(!s.RelicDefeated||s.LibraryBooks==CampaignQuestGoals.Library.Target)&&(!reward||s.RelicDefeated)&&(!s.RelicWarningSeen||s.LibraryBooks==CampaignQuestGoals.Library.Target);
    }
}
