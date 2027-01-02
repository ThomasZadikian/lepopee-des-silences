using static NativePrologueInventory;

// Reusable counter objective. Goal and current facts are independent of
// the quest view. Completion logic and the progress label read the same
// contract; no shadow counter is introduced into save files.
internal sealed record QuestCounterGoal(string QuestId,int Target,Func<NativePrologueInventory,int> Current,
    Func<NativePrologueInventory,bool> Visible,string Prefix,string? CompletionText=null,
    Func<NativePrologueInventory,string[]>? Steps=null,Func<NativePrologueInventory,string?>? Condition=null,
    Func<NativePrologueInventory,bool>? ReceiptConfirmed=null)
{
    internal bool Satisfied(NativePrologueInventory bag)=>Current(bag)==Target;
    internal QuestEntry? Project(NativePrologueInventory bag,bool unreachable)
    {
        if(!Visible(bag))return null;
        bool done=ReceiptConfirmed?.Invoke(bag)??Satisfied(bag);
        int current=Current(bag);
        string counter=$"{current}/{Target}";
        string objective=done&&CompletionText!=null?CompletionText:string.IsNullOrEmpty(Prefix)?counter:$"{Prefix} ({counter}).";
        return CampaignQuestCatalog.Require(QuestId).Project(CampaignQuestCatalog.State(done,missed:unreachable),objective,
            Steps?.Invoke(bag)??[],Condition:Condition?.Invoke(bag),Progress:new(current,Target,Prefix));
    }
}

internal static class CampaignQuestGoals
{
    sealed record ArtFact(string Label,Func<NativePrologueInventory,bool> Check,Func<Snapshot,bool> Saved);
    static readonly ArtFact[] artFacts=
    [
        new("Voile : retrouver un objet dissimulé",bag=>LensHiddenSites.Any(bag.Collected),
            s=>(s.Pickups??[]).Any(p=>p!=null&&LensHiddenSites.Contains(p.Site))),
        new("Analyse : déchiffrer la tablette",bag=>bag.LensNoteTranslated,s=>s.LensNoteTranslated),
        new("Télékinésie : dégager le passage",bag=>bag.LensRockMoved,s=>s.LensRockMoved),
        new("Apaisement : soigner le petit rat",bag=>bag.LensRatHealed,s=>s.LensRatHealed)
    ];
    internal static string[] CompletedArts(NativePrologueInventory bag)=>artFacts.Where(f=>f.Check(bag)).Select(f=>f.Label).ToArray();
    internal static bool ArtsSatisfied(Snapshot snapshot)=>artFacts.All(f=>f.Saved(snapshot));

    internal static readonly QuestCounterGoal Temple=new(TempleExplorationQuest,TempleRoomKeys.Length,
        bag=>bag.TempleRoomsVisited,bag=>bag.TempleRoomsVisited>0,"");
    internal static readonly QuestCounterGoal Library=new(LibraryQuest,TempleLibraryTexts.Books.Length,
        bag=>bag.LibraryBooksRead,bag=>bag.LibraryBooksRead>=0,"Lire trois livres du monde d’autrefois","Trois livres du monde d’autrefois ont été lus.",
        bag=>Enumerable.Range(1,bag.LibraryBooksRead).Select(n=>$"Livre {n} déchiffré").ToArray(),
        bag=>!bag.ArtsIntroduced?"L’Analyse de Satyr est nécessaire.":null);
    internal static readonly QuestCounterGoal Arts=new(ArtsQuest,artFacts.Length,
        bag=>artFacts.Count(f=>f.Check(bag)),bag=>bag.ArtsIntroduced,"Utiliser les Arts des quatre personnages pour faire une découverte","Les quatre Arts ont été utilisés.",
        CompletedArts,ReceiptConfirmed:bag=>bag.ArtsQuestCompleted);
}
