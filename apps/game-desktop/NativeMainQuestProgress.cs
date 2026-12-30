internal sealed partial class NativePrologueInventory
{
    internal const string ExpeditionStoryQuest="temple-expedition-main",DepthsStoryQuest="temple-depths-main";
    internal bool ExpeditionStoryReached=>VisitedTempleRoom("grotte")||Grotto.Presented||FernIntroComplete;
    internal bool ExpeditionStoryRewarded=>Experience.HasDiscovery(ExpeditionStoryQuest);
    internal bool DepthsStoryRewarded=>Experience.HasDiscovery(DepthsStoryQuest);

    // Called at the end of the actual first arrival conversation, never from
    // a map lookup, a quest journal or an isolated visual preview.
    internal bool CompleteTempleExpedition()=>ArtsIntroduced&&ExpeditionStoryReached&&Grotto.Presented&&
        AwardQuestXp(ExpeditionStoryQuest,"L’expédition du temple",6);

    // The four allies have participated in the expedition; Hizumi receives
    // her earned experience too, even though she is absent after the scene.
    internal bool CompleteTempleDepths(NoOoluthProgress progress)=>ArtsIntroduced&&progress.OpeningComplete&&progress.HizumiMissing&&
        AwardQuestXp(DepthsStoryQuest,"Les profondeurs du temple",6);
}
