using Godot;

internal sealed partial class ExplorerNotebook
{
    Func<IReadOnlyList<Trail>?>? readTrails;
    Action<string?>? chooseTrail;
    string? selectedTrail;
    bool readingShore;
    internal void BindTrails(Func<IReadOnlyList<Trail>?> read,Action<string?> choose)
    {
        readTrails=read;chooseTrail=choose;
    }

    void RenderTrails()
    {
        if(readTrails?.Invoke() is not {} entries)return;
        var active=entries.FirstOrDefault(e=>e.Id==selectedTrail)??entries.FirstOrDefault();
        selectedTrail=active?.Id;
        var pin=NativeProfile.NoOoluth.Pin;
        var ochre=new Color("#774828");
        var ivory=new Color("#f1dfbf");
        void Text(string words,int x,int y,int width,int height,int size,Color color,bool title=false)
        {
            var label=Write(journal,words,new(x,y),new(width,height),size,color);
            if(title)label.AddThemeFontOverride("font",headings);
            if(x<750)label.AddThemeColorOverride("font_shadow_color",Colors.Transparent);
        }
        void Rule(int x,int y,Color color)=>journal.AddChild(new ColorRect{Position=new(x,y),Size=new(540,1),
            Color=new(color,.48f),MouseFilter=MouseFilterEnum.Ignore});
        void Select(string id,string focus)
        {
            selectedTrail=id;Render();
            journal.GetNodeOrNull<Button>(focus)?.GrabFocus();
        }
        void ActionButton(string name,string label,int x,int y,int width,Action press)
        {
            var button=Styled(label,new(x,y),new(width,52),21);
            button.Name=name;button.Pressed+=press;journal.AddChild(button);
        }

        var progress=NativeProfile.NoOoluth;
        var marks=progress.Shore;
        if(marks!=0)
        {
            ActionButton("ShoreNotes",readingShore?"Retour aux pistes":"Le rivage absent",115,751,520,()=>
            {
                readingShore=!readingShore;Render();journal.GetNode<Button>("ShoreNotes").GrabFocus();
            });
            if(readingShore)
            {
                Text("MARAIS DE VERRE    /    RELEVÉS",114,200,550,30,18,ochre);
                Text("Le rivage absent",110,231,565,66,47,Ink,true);
                Rule(114,305,ochre);
                bool scale=marks.HasFlag(NoOoluthProgress.Trace.Scale);
                bool bark=(marks&(NoOoluthProgress.Trace.Bark|NoOoluthProgress.Trace.Reed))!=0;
                bool spiral=marks.HasFlag(NoOoluthProgress.Trace.Spiral);
                void Note(int y,string title,bool seen,string copy,string hint)
                {
                    Text((seen?"◆  ":"◇  ")+title,115,y,520,44,30,Ink,true);
                    Text(seen?copy:hint,118,y+46,530,80,21,ochre);
                }
                Note(328,"Le Bassin suspendu",scale,"Sur l’os, trois écritures. Les derniers traits sont à hauteur d’enfant.","Chercher la ligne de crue sur le pilier de la rive nord.");
                Note(464,"Les berges",bark,"Les petites stries comptent les retraits de l’eau. La longue donne la hauteur de référence.","Comparer les écorces au nord des Berges ou à l’est du Marécage.");
                Note(600,"Le Lit des ammonites",spiral,"La dernière boucle de la spirale gravée se fond dans une coquille fossile.","Suivre la rive vers l’est du Marécage. Examiner les pierres à l’entrée du Lit.");
                Text(progress.ShoreKnown?"À hauteur d’eau":"Une ligne blanche",837,252,558,72,43,Gold,true);
                Text(progress.ShoreKnown?
                    "En superposant nos empreintes, les grands traits se rejoignent. Les gardiens des eaux ont pris les os pour bornes. Une famille a continué les relevés, génération après génération, toujours plus bas.":
                    "Pourquoi les repères de crue continuent-ils au-dessus du vide ? Gardons les empreintes à la même échelle pour comparer leurs hauteurs.",840,350,536,245,24,ivory);
                if(progress.ShoreKnown)
                {
                    Text("Une mer, ici ? Le tracé seul ne suffit pas à le prouver.",840,603,530,90,23,ivory);
                    Text("Broche isolante obtenue  ·  Calque dans l’atlas",840,721,540,70,21,Gold);
                }
                return;
            }
        }
        Text("NO’OOLUTH    /    JOURNAL DE TERRAIN",114,200,550,30,18,ochre);
        Text("Sur les traces d’Hizumi",110,231,565,66,47,Ink,true);
        Rule(114,305,ochre);
        string[] titles=["Dernier indice","Passages à revisiter","Abris découverts"];
        string[] empty=["Moteno conseille d’examiner les traces près des abris.",
            "Aucune traversée saisonnière repérée.","Aucun abri repéré."];
        foreach(var kind in Enum.GetValues<TrailKind>())
        {
            int index=(int)kind,y=333+index*139;
            var options=entries.Where(e=>e.Kind==kind).ToArray();
            var choice=options.FirstOrDefault(e=>e.Id==selectedTrail)??options.FirstOrDefault();
            var name="Trail"+kind;
            if(choice==null)Text(titles[index],115,y,520,44,31,Ink,true);
            else
            {
                string prefix=active?.Kind==kind?"◆  ":"◇  ";
                ActionButton(name,prefix+titles[index],114,y,539,()=>Select(choice.Id,name));
            }
            Text((kind==TrailKind.Observation?options.FirstOrDefault():choice)?.Title??empty[index],118,y+60,530,61,21,ochre);
        }
        if(marks==0)Text("Tab · Parcourir les choix     Entrée · Valider",116,765,555,32,18,ochre);
        if(active==null)
        {
            Text("Le conseil de Moteno",837,252,558,72,43,Gold,true);
            Text("Chercher les abris de la forêt et observer les traces. Seuls les lieux déjà explorés pourront être épinglés.",840,360,540,180,25,ivory);
            return;
        }

        var group=entries.Where(e=>e.Kind==active.Kind).ToArray();
        int number=Array.IndexOf(group,active);
        string heading=active.Kind==TrailKind.Observation?"NOTES DE TERRAIN":active.Kind==TrailKind.Crossing?"TRAVERSÉES":"REFUGES";
        Text($"{heading}    /    {number+1} sur {group.Length}",840,200,530,34,19,Gold);
        Text(active.Title,835,242,560,101,active.Title.Length>38?33:39,ivory,true);
        if(pin?.Id==active.Id)
        {
            var badge=new Control{Position=new(1330,192),Size=new(44,44),MouseFilter=MouseFilterEnum.Ignore};
            badge.Draw+=()=>NoOoluthCartography.DrawPin(badge,new(22,25),13,Gold);
            journal.AddChild(badge);
        }
        Rule(840,350,Gold);
        Text(active.Status,840,370,545,45,22,Gold);
        string detail=active.Marker.RegionId is {} region?NoOoluthProgress.RegionName(region)+"\n"+active.Note:active.Note;
        Text(detail,840,424,545,150,22,ivory);
        if(active.SeasonChange!=null)Text(active.SeasonChange,840,577,550,52,19,Gold);
        if(group.Length>1)
        {
            ActionButton("PreviousTrail","‹  Précédent",840,647,250,()=>Select(group[(number+group.Length-1)%group.Length].Id,"PreviousTrail"));
            ActionButton("NextTrail","Suivant  ›",1120,647,260,()=>Select(group[(number+1)%group.Length].Id,"NextTrail"));
        }
        bool pinned=pin?.Id==active.Id;
        ActionButton("PinTrail",pinned?"Retirer l’épingle":pin!=null?"Déplacer l’épingle ici":"Épingler sur la carte",840,720,540,()=>
        {
            chooseTrail!(pinned?null:active.Id);
            Select(active.Id,"PinTrail");
        });
    }
}
