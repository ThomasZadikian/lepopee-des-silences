using Godot;

internal enum QuestState { InProgress, Waiting, Ready, Complete, Missed }
internal enum QuestKind { Main, Secondary, Expedition, Hunt, Mystery, Tertiary }

internal sealed record QuestEntry(string Id,string Title,QuestKind Kind,QuestState State,
    string Context,string Objective,string[] Completed,string? Condition=null,string? Reward=null,
    Vector2? Destination=null,string? Place=null)
{
    internal bool Open=>State is QuestState.InProgress or QuestState.Waiting or QuestState.Ready;
    internal string Status=>State switch
    {
        QuestState.Waiting=>"En attente",QuestState.Ready=>"À rendre",QuestState.Complete=>"Terminée",
        QuestState.Missed=>"Clôturée",_=>"En cours"
    };
    internal string Category=>Kind switch
    {
        QuestKind.Main=>"Histoire principale",QuestKind.Expedition=>"Expéditions",
        QuestKind.Hunt=>"Chasses",QuestKind.Mystery=>"Mystères",QuestKind.Tertiary=>"Quêtes tertiaires",_=>"Quêtes secondaires"
    };
}

// The register is a presentation of existing authored progression, never a
// second authority for rewards, encounter resolution or access to a passage.
internal sealed class QuestTracking
{
    internal const string Main="main";
    internal sealed record Snapshot(string[] Followed,string Active,bool Collapsed,string[] Known);
    internal static readonly string[] Ids=[Main,NativePrologueInventory.TempleSecretsQuest,NativePrologueInventory.ArtsQuest,NativePrologueInventory.TempleExplorationQuest,"temple-priestess",NativePrologueInventory.LibraryQuest,NativePrologueInventory.LibraryRelicQuest,"alex","temple-runes","temple-rock","temple-salamander","calf","shore","survey","grove","bell","station","sea","galleries","convoy","pump","studies","hunter"];
    readonly List<string> followed=[];
    readonly HashSet<string> known=new(StringComparer.Ordinal);
    internal string Active{get;private set;}=Main;
    internal bool Collapsed{get;private set;}
    internal bool Knows(string id)=>known.Contains(id);
    internal bool Discover(string id)=>id!=Main&&Ids.Contains(id,StringComparer.Ordinal)&&known.Add(id);
    internal bool IsFollowed(string id)=>id==Main||followed.Contains(id);
    internal void FollowCounter(string id)
    {if(id!=Main&&Ids.Contains(id,StringComparer.Ordinal)&&!followed.Contains(id)&&followed.Count<2)followed.Add(id);}

    internal QuestEntry[] Visible(IReadOnlyList<QuestEntry> entries)
        =>entries.Where(q=>q.Open&&IsFollowed(q.Id)).OrderBy(q=>q.Kind==QuestKind.Main?0:q.Id==EffectiveActive(entries)?1:2).ToArray();
    internal string EffectiveActive(IReadOnlyList<QuestEntry> entries)
        =>entries.Any(q=>q.Id==Active&&q.Open&&IsFollowed(q.Id))?Active:Main;
    internal void Select(string id,IReadOnlyList<QuestEntry> entries)
    {
        if(!entries.Any(q=>q.Id==id&&q.Open))return;
        if(id!=Main&&!followed.Contains(id))
        {
            followed.RemoveAll(f=>entries.All(q=>q.Id!=f||!q.Open));
            if(followed.Count>=2)followed.RemoveAt(0);
            followed.Add(id);
        }
        Active=id;Collapsed=false;
    }
    internal void Unfollow(string id)
    {if(id==Main)return;followed.Remove(id);if(Active==id)Active=Main;}
    internal void ToggleCollapsed()=>Collapsed=!Collapsed;
    internal Snapshot? Export()=>followed.Count==0&&Active==Main&&!Collapsed&&known.Count==0?null:
        new(followed.ToArray(),Active,Collapsed,known.Order(StringComparer.Ordinal).ToArray());
    internal static bool Valid(Snapshot? s)=>s==null||s.Followed is {Length:<=2}&&s.Known!=null&&s.Known.Length<=Ids.Length-1&&
        s.Followed.Distinct(StringComparer.Ordinal).Count()==s.Followed.Length&&s.Known.Distinct(StringComparer.Ordinal).Count()==s.Known.Length&&
        s.Followed.All(id=>id!=Main&&Ids.Contains(id,StringComparer.Ordinal))&&s.Known.All(id=>id!=Main&&Ids.Contains(id,StringComparer.Ordinal))&&
        (s.Active==Main||s.Followed.Contains(s.Active,StringComparer.Ordinal));
    internal static QuestTracking Restore(Snapshot? s)
    {
        if(!Valid(s))throw new InvalidDataException("Suivi des quêtes invalide.");
        var result=new QuestTracking();if(s==null)return result;
        result.followed.AddRange(s.Followed);result.known.UnionWith(s.Known);
        result.Active=s.Active;result.Collapsed=s.Collapsed;return result;
    }
    internal static bool Equivalent(Snapshot? a,Snapshot? b)=>a==null||b==null?a==null&&b==null:
        a.Active==b.Active&&a.Collapsed==b.Collapsed&&a.Followed.SequenceEqual(b.Followed)&&a.Known.SequenceEqual(b.Known);
}

internal static class QuestRegistry
{
    static readonly string[] TeamObjectives=["Retrouvez Basile au camp des fouilles.","Faites connaissance avec Hizumi.","Retrouvez Mina et Satyr.","Retournez voir Basile avec votre équipe."];
    const string TeamContext="Basile m’attend au camp des fouilles. Il a réuni une équipe d’experts pour explorer un temple particulièrement ancien. Avant de nous aventurer dans les ruines, je dois retrouver mes compagnons et prendre connaissance de ses consignes.";
    const string TeamReward="2 % de la barre d’XP de chaque allié, deux herbes médicinales et deux herbes de mana.";
    internal const string ExpeditionTitle="L’expédition du temple",DepthsTitle="Les profondeurs du temple";
    internal const string ExpeditionContext="Basile a confié à notre groupe l’exploration d’un temple dont les premières fouilles ont laissé de nombreuses questions.";
    internal const string DepthsContext="Les souterrains recèlent des vestiges et des phénomènes que personne ne sait expliquer. Nous devons poursuivre notre exploration.";
    internal const string MainChapterReward="6 % de la barre d’XP de chaque allié.";
    const string SecretsContext="Deux des compagnons de Basile ont perdu la raison en explorant les profondeurs du temple. Nous devons poursuivre leur expédition et découvrir ce qui s’y est produit.";
    internal static string[] DepthsSteps(NativePrologueInventory bag)
    {
        List<string> steps=[];
        if(bag.Grotto.Presented)steps.Add("Atteindre la grotte");
        if(bag.Grotto.Resolved)steps.Add("Vaincre la salamandre géante");
        if(bag.Grotto.AftermathComplete)steps.Add("Ouvrir la porte");
        if(bag.FernIntroComplete)steps.Add("Découvrir la Faille des fougères");
        return steps.ToArray();
    }
    static bool TeamBriefed(NativePrologueInventory bag,int? phase=null)=>bag.CampTeamCompleted||bag.TemplePresented||bag.TempleRoomsVisited>0||bag.ArtsIntroduced||phase>=4;
    internal static List<QuestEntry> Prologue(string main,NativePrologueInventory bag,string location,int? campPhase=null)
    {
        bool briefed=TeamBriefed(bag,campPhase);
        List<QuestEntry> result=briefed||location!="Camp des fouilles"
            ?[new(QuestTracking.Main,bag.ExpeditionStoryReached?DepthsTitle:ExpeditionTitle,QuestKind.Main,QuestState.InProgress,
                bag.ExpeditionStoryReached?DepthsContext:ExpeditionContext,main,
                bag.ExpeditionStoryReached?DepthsSteps(bag):[],
                Reward:MainChapterReward,Place:location)]
            :[new(QuestTracking.Main,"L’équipe d’expédition",QuestKind.Main,QuestState.InProgress,TeamContext,
                TeamObjectives[Math.Clamp(campPhase??0,0,3)],TeamObjectives.Take(Math.Clamp(campPhase??0,0,3)).ToArray(),Reward:TeamReward,Place:location)];
        AppendPrologueHistory(result,bag,location,briefed);
        return result;
    }
    internal static void AppendPrologueHistory(List<QuestEntry> list,NativePrologueInventory bag,string location,bool teamBriefed=false,bool depthsComplete=false)
    {
        bool irreversible=bag.FernIntroComplete||location=="No’Ooluth";
        if(teamBriefed||TeamBriefed(bag))
        {
            list.Add(new("camp-team-history","L’équipe d’expédition",QuestKind.Main,QuestState.Complete,TeamContext,
                "L’équipe a reçu ses consignes.",TeamObjectives,Reward:TeamReward));
            bool entered=bag.TemplePresented||bag.TempleRoomsVisited>0||bag.ArtsIntroduced;
            bool gallery=bag.VisitedTempleRoom("gallery")||bag.VisitedTempleRoom("lentilles")||bag.ArtsIntroduced;
            list.Add(new(NativePrologueInventory.TempleSecretsQuest,"Les secrets du temple",QuestKind.Secondary,
                bag.ArtsIntroduced?QuestState.Complete:QuestState.InProgress,SecretsContext,
                bag.ArtsIntroduced?"La salle des éclairages autonomes et les Arts ont été découverts.":!entered?"Pénétrez dans le temple.":!gallery?"Trouvez le passage vers les souterrains.":"Explorez la salle des éclairages autonomes.",
                bag.ArtsIntroduced?["Pénétrer dans le temple","Trouver le passage vers les souterrains","Découvrir les Arts"]:gallery?["Pénétrer dans le temple","Trouver le passage vers les souterrains"]:entered?["Pénétrer dans le temple"]:[],
                Reward:"3 % de la barre d’XP de chaque allié."));
        }
        if(bag.ExpeditionStoryReached||location=="No’Ooluth")
            list.Add(new("prologue-history",ExpeditionTitle,QuestKind.Main,QuestState.Complete,ExpeditionContext,
                "La grotte des canaux a été atteinte.",["Rejoindre le temple","Explorer ses premières salles","Traverser les galeries obscures"],
                Reward:bag.ExpeditionStoryRewarded?MainChapterReward:null));
        if(depthsComplete)
            list.Add(new("temple-depths-history",DepthsTitle,QuestKind.Main,QuestState.Complete,DepthsContext,
                "La forêt de No’Ooluth a été découverte et l’œil a enlevé Hizumi.",
                ["Explorer la grotte","Vaincre la salamandre géante","Traverser la Faille des fougères et le corridor","Découvrir No’Ooluth","Assister à l’enlèvement d’Hizumi"],
                Reward:bag.DepthsStoryRewarded?MainChapterReward:null));
        if(bag.TempleRoomsVisited>0)
            list.Add(new(NativePrologueInventory.TempleExplorationQuest,"Explorer le temple",QuestKind.Secondary,
                bag.TempleExplorationComplete?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Explorer le temple entièrement en découvrant toutes les pièces.",
                $"{bag.TempleRoomsVisited}/{NativePrologueInventory.TempleRoomKeys.Length}",[],
                Reward:"10 % de la barre d’XP de chaque allié et quatre capes d’explorateur aguerri."));
        if(bag.LibraryBooksRead>=0)
            list.Add(new(NativePrologueInventory.LibraryQuest,"Le monde d’autrefois ?",QuestKind.Tertiary,
                bag.LibraryBooksRead==3?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Des livres anciens témoignent d’un monde aujourd’hui oublié.",
                bag.LibraryBooksRead==3?"Trois livres du monde d’autrefois ont été lus.":$"Lire trois livres du monde d’autrefois ({bag.LibraryBooksRead}/3).",
                Enumerable.Range(1,bag.LibraryBooksRead).Select(n=>$"Livre {n} déchiffré").ToArray(),
                Condition:!bag.ArtsIntroduced?"L’Analyse de Satyr est nécessaire.":null,
                Reward:"3 % de la barre d’XP de chaque allié et des feuilles de ciguë.",Place:"Bibliothèque du temple"));
        if(bag.LibraryBooksRead==3)
            list.Add(new(NativePrologueInventory.LibraryRelicQuest,"Trouver la breloque",QuestKind.Tertiary,
                bag.RelicClaimed?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Les livres évoquent un trésor de l’empereur conservé au sous-sol.",bag.RelicClaimed?"La breloque de l’empereur a été retrouvée.":bag.RelicDefeated?"Ramassez la breloque.":"Trouvez la mystérieuse breloque.",bag.RelicDefeated?["Vaincre le Fantôme des vieilles guerres"]:[],
                Reward:"Breloque de l’empereur et 4 % de la barre d’XP de chaque allié.",Place:"Chambre retirée"));
        if(bag.PriestessInscriptionRead)
            list.Add(new("temple-priestess","La prière de la prêtresse",QuestKind.Tertiary,
                bag.PriestessReceived?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Une inscription ancienne semble inviter les voyageurs à accomplir un geste devant la statue.",
                bag.PriestessReceived?"La bénédiction a été reçue.":"Examinez la statue de la prêtresse.",
                bag.PriestessReceived?["Lire l’inscription","S’agenouiller devant la statue"]:["Lire l’inscription"],
                Reward:bag.PriestessReceived?"Le prochain dégât subi par le Porteur est réduit de 50 %.":null,Place:"Vestibule du temple"));
        if(bag.HasAlexPencil||bag.AlexPencilReturned)
            list.Add(new("alex","Le crayon oublié",QuestKind.Tertiary,bag.AlexPencilReturned?QuestState.Complete:irreversible?QuestState.Missed:QuestState.Ready,
                "Un vieux crayon a été retrouvé parmi le matériel de fouilles. Basile pourra sans doute nous dire à qui il appartenait.",
                bag.AlexPencilReturned?"Le crayon a été rendu à Basile.":irreversible?"Le retour au camp n’est plus possible.":"Montrez le crayon à Basile au camp.",
                bag.AlexPencilReturned?["Retrouver le crayon","Le remettre à Basile"]:["Retrouver le crayon"],Reward:bag.AlexPencilReturned?"Deux herbes médicinales et une pierre gravée rouge.":null,Place:"Camp des fouilles"));
        if(bag.ArtsIntroduced)
            list.Add(new(NativePrologueInventory.ArtsQuest,"Découvrir les Arts",QuestKind.Secondary,
                bag.ArtsQuestCompleted?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Les compagnons viennent de présenter leurs Arts. Il est temps de les mettre en pratique dans cette salle.",
                bag.ArtsQuestCompleted?"Les quatre Arts ont été utilisés.":$"Utiliser les Arts des quatre personnages pour faire une découverte ({bag.ArtsDiscoveries.Length}/4).",
                bag.ArtsDiscoveries,Reward:"3 % de la barre d’XP de chaque allié et deux herbes médicinales.",Place:"Chambre des lentilles voilées"));
        if(bag.Grotto.RunesObserved||bag.Grotto.RunesAnalyzed)
            list.Add(new("temple-runes","Les quatre runes",QuestKind.Mystery,bag.Grotto.RunesAnalyzed?QuestState.Complete:irreversible?QuestState.Missed:QuestState.InProgress,
                "Quatre signes anciens ont été gravés sur la paroi de la grotte.",bag.Grotto.RunesAnalyzed?"Satyr a traduit les quatre signes.":irreversible?"Le retour à la grotte n’est plus possible.":"Déchiffrez les signes avec l’Art de Satyr.",
                bag.Grotto.RunesAnalyzed?["Observer les runes","Déchiffrer leur message"]:["Observer les runes"],Place:"Grotte de la Salamandre"));
        if(bag.Grotto.PlantTriggered)
            list.Add(new("temple-salamander","La salamandre géante",QuestKind.Secondary,bag.Grotto.AftermathComplete?QuestState.Complete:QuestState.InProgress,
                "Une entité s’est emparée de la petite salamandre. La grotte s’est embrasée de lumière rouge.",bag.Grotto.AftermathComplete?"La porte de la grotte s’est ouverte.":"Survivez à la salamandre géante.",
                bag.Grotto.AftermathComplete?["Vaincre la salamandre","Observer l’étrange entité"]:[],Place:"Grotte de la Salamandre"));
    }
}
