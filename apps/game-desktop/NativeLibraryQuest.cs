using Leds.GameEngine.Domain.Runs;

internal sealed partial class NativePrologueInventory
{
    internal const string LibraryQuest="temple-library", LibraryRelicQuest="temple-relic", LibraryHemlockSite="bibliotheque-cigue";
    internal int LibraryBooksRead {get;private set;}=-1;
    internal bool ObserveLibraryBook()
    {
        if(FernIntroComplete||LibraryBooksRead>=0)return false;
        LibraryBooksRead=0;Quests.Discover(LibraryQuest);return true;
    }
    internal bool ReadLibraryBook(int number)
    {
        if(FernIntroComplete||LibraryBooksRead<0||number!=LibraryBooksRead+1||number>3)return false;
        return TryApplyContextualArt("thomas","read-ancient-text",()=>
        {
            if(number==3)
            {
                var item=CreatePickup(new(LibraryHemlockSite,Guid.NewGuid(),DateTime.UtcNow));
                LastGains=Experience.DiscoverQuestPercentage(LibraryQuest,3,Expedition);
                if(LastGains.Count!=Expedition.Length)throw new InvalidOperationException("Récompense de la bibliothèque incohérente.");
                collected.Add(LibraryHemlockSite,item);
                Quests.Discover(LibraryRelicQuest);
                LatestDiscovery=new("Le monde d’autrefois ?",3,LastGains,LibraryQuest);
            }
            LibraryBooksRead=number;
            return true;
        });
    }
    static bool ValidLibraryProgress(Snapshot s)
    {
        if(s.LibraryBooks is < -1 or >3||(s.LibraryBooks>0&&!s.ArtsIntroduced))return false;
        bool done=s.LibraryBooks==3;
        bool found=(s.Pickups??[]).Any(p=>p?.Site==LibraryHemlockSite);
        bool receipt=(s.Experience?.Receipts??[]).Contains("find/"+LibraryQuest,StringComparer.Ordinal);
        return done==found&&done==receipt;
    }
}

internal static class TempleLibraryTexts
{
    internal static readonly string[] Books=[
        "[…] Les guerres continuent de faire rage. Il paraît bien malheureux de voir autant d’hommes et de femmes mourir pour une cause si vaine et si dérisoire que le soi-disant trésor de l’empereur. Il s’agit simplement d’une vieille breloque conservée dans une pièce au sous-sol. Si l’empereur savait que des milliers de personnes sont déjà mortes pour ça… il serait profondément peiné. Bonheur pour lui de ne pas pouvoir le voir. […]",
        "[…] Il aura fallu compter 13 années pour que cette guerre futile prenne fin et que le nouvel Empereur touche la breloque et la balance au sol. Quelle hérésie. Mais je ne peux rien dire ; ma survie tient déjà du miracle et je dois être taiseux sur mes avis. L’empereur Augustus III ne mérite en rien le titre « Augustus » auquel l’empereur précédent avait tellement fait honneur en modernisant notre belle région d’Estrim avec ses « machines à vapeur » si géniales et presque… magiques. […]",
        "[…] Augustus III est mort. L’assassinat a réussi et ce bougre de tortionnaire ne fera plus jamais de mal à qui que ce soit. Battre ainsi la fille de notre empereur Augustus II ; la jeter dans les quartiers pauvres et la laisser aux mains de ces immondes puants, de ces monstres à peine humains qui sentent le crottin et la paille humide. Je suis fier de pouvoir dire que j’ai concocté moi-même le poison qui aura servi ma vengeance et même si je serai pendu demain pour régicide, je mourrai la tête haute, et le cou empli de fierté."
    ];
    internal const string Sketch="Une petite esquisse de la région d’Estrim est présente.";
    internal const string Find="Vous trouvez une feuille séchée coincée entre deux pages.";
}
