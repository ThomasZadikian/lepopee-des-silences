using Godot;

internal enum QuestState { InProgress, Waiting, Ready, Complete, Missed }
internal enum QuestKind { Main, Secondary, Expedition, Hunt, Mystery }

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
        QuestKind.Hunt=>"Chasses",QuestKind.Mystery=>"Mystères",_=>"Quêtes secondaires"
    };
}

// The register is a presentation of existing authored progression, never a
// second authority for rewards, encounter resolution or access to a passage.
internal sealed class QuestTracking
{
    internal const string Main="main";
    internal sealed record Snapshot(string[] Followed,string Active,bool Collapsed,string[] Known);
    internal static readonly string[] Ids=[Main,"alex","temple-runes","temple-rock","temple-salamander","calf","shore","survey","grove","bell","station","sea","galleries","convoy","pump","studies","hunter"];
    readonly List<string> followed=[];
    readonly HashSet<string> known=new(StringComparer.Ordinal);
    internal string Active{get;private set;}=Main;
    internal bool Collapsed{get;private set;}
    internal bool Knows(string id)=>known.Contains(id);
    internal bool Discover(string id)=>id!=Main&&Ids.Contains(id,StringComparer.Ordinal)&&known.Add(id);
    internal bool IsFollowed(string id)=>id==Main||followed.Contains(id);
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
    internal static bool Valid(Snapshot? s)=>s==null||s.Followed is {Length:<=2}&&s.Known is {Length:<=17}&&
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
    internal static List<QuestEntry> Prologue(string main,NativePrologueInventory bag,string location)
    {
        List<QuestEntry> result=[new(QuestTracking.Main,"L’expédition du temple",QuestKind.Main,QuestState.InProgress,
            "Basile a confié à notre groupe l’exploration d’un temple dont les premières fouilles ont laissé de nombreuses questions.",main,[],Place:location)];
        AppendPrologueHistory(result,bag,location);
        return result;
    }
    internal static void AppendPrologueHistory(List<QuestEntry> list,NativePrologueInventory bag,string location)
    {
        bool irreversible=bag.FernIntroComplete||location=="No’Ooluth";
        if(location=="No’Ooluth")
            list.Add(new("prologue-history","L’expédition du temple",QuestKind.Main,QuestState.Complete,
                "Au-delà du vieux temple, une forêt impossible s’étend sous trois soleils.","Le passage vers No’Ooluth a été découvert.",
                ["Explorer le temple","Traverser la Faille des fougères","Rejoindre No’Ooluth"]));
        if(bag.HasAlexPencil||bag.AlexPencilReturned)
            list.Add(new("alex","Le crayon oublié",QuestKind.Secondary,bag.AlexPencilReturned?QuestState.Complete:irreversible?QuestState.Missed:QuestState.Ready,
                "Un vieux crayon a été retrouvé parmi le matériel de fouilles. Basile pourra sans doute nous dire à qui il appartenait.",
                bag.AlexPencilReturned?"Le crayon a été rendu à Basile.":irreversible?"Le retour au camp n’est plus possible.":"Montrez le crayon à Basile au camp.",
                bag.AlexPencilReturned?["Retrouver le crayon","Le remettre à Basile"]:["Retrouver le crayon"],Reward:bag.AlexPencilReturned?"Deux herbes médicinales et une pierre gravée rouge.":null,Place:"Camp des fouilles"));
        if(bag.LensNoteObserved||bag.LensNoteTranslated||bag.LensRockObserved||bag.LensRockMoved)
            list.Add(new("temple-rock","Une issue condamnée",QuestKind.Secondary,bag.LensRockMoved?QuestState.Complete:QuestState.InProgress,
                "L’accès aux souterrains est barré par un imposant rocher. Les notes de l’atelier pourraient nous aider à comprendre pourquoi.",
                bag.LensRockMoved?"Le passage vers les souterrains est dégagé.":bag.LensNoteTranslated?"Trouvez comment dégager le rocher avec les Arts.":"Examinez les notes de l’atelier et le rocher.",
                bag.LensRockMoved?["Examiner l’obstacle","Dégager le passage"]:bag.LensNoteTranslated?["Déchiffrer les notes de l’atelier"]:[],Place:"Chambre des Arts"));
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
