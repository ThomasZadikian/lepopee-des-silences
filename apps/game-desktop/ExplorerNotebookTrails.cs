using Godot;
using Station=NoOoluthProgress.Station;
using Bell=NoOoluthProgress.Bell;
using Grove=NoOoluthProgress.Grove;
using Survey=NoOoluthProgress.Survey;
using Track=NoOoluthProgress.Track;

internal sealed partial class ExplorerNotebook
{
    Func<IReadOnlyList<Trail>?>? readTrails;
    Action<string?>? chooseTrail;
    string? selectedTrail;
    enum FieldNote { None, Shore, Calf, Survey, Grove, Bell, Station, Sea, Galleries, Convoy, Studies }
    FieldNote fieldNote;
    bool readingShore=>fieldNote==FieldNote.Shore;
    bool readingCalf=>fieldNote==FieldNote.Calf;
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
            var button=Styled(label,new(x,y),new(width,52),width<110?15:width<150?18:21);
            if(width<90)
            {
                // Styled creates fresh style boxes for this button only.
                foreach(var state in new[]{"normal","hover","pressed","focus","disabled"})
                {
                    var box=button.GetThemeStylebox(state);
                    box.ContentMarginLeft=box.ContentMarginRight=9;
                }
            }
            button.Name=name;button.Pressed+=press;journal.AddChild(button);button.ResetSize();
        }

        var progress=NativeProfile.NoOoluth;
        var marks=progress.Shore;
        var tracks=progress.Tracks;
        var survey=progress.SurveyMarks;
        List<(FieldNote Note,string Name,string Full,string Short)> notes=[];
        if(tracks!=0)notes.Add((FieldNote.Calf,"CalfNotes","Le sentier des petits","Les petits"));
        if(marks!=0)notes.Add((FieldNote.Shore,"ShoreNotes","Le rivage absent","Le rivage"));
        if(survey!=0)notes.Add((FieldNote.Survey,"SurveyNotes","La ligne qui marchait","La lisière"));
        var folds=progress.Folds;
        if(folds!=0)notes.Add((FieldNote.Grove,"GroveNotes","Les arbres qui respirent","Bosquet"));
        var bell=progress.Knocks;
        if(bell!=0)notes.Add((FieldNote.Bell,"BellNotes","La cloche d’en dessous","Cloche"));
        var wind=progress.Draft;
        bool stationKnown=(wind&(Station.Plate|Station.Fissure|Station.Lift|Station.Breath))!=0;
        if(stationKnown)notes.Add((FieldNote.Station,"StationNotes","Le poste sans sommet","Poste"));
        for(int i=0;i<notes.Count;i++)
        {
            var (note,name,full,shortTitle)=notes[i];
            int pitch=528/notes.Count;
            string label=fieldNote==note?(notes.Count>=3?"Retour":"Retour aux pistes"):notes.Count>=3?shortTitle:full;
            if(notes.Count>=4&&fieldNote!=note)
                label=note switch{FieldNote.Calf=>"Petits",FieldNote.Shore=>"Rivage",FieldNote.Survey=>"Crêtes",FieldNote.Station=>"Poste",FieldNote.Bell=>"Cloche",_=>notes.Count>=5?"Plis":"Bosquet"};
            ActionButton(name,label,115+i*pitch,751,pitch-8,()=>
            {
                fieldNote=fieldNote==note?FieldNote.None:note;
                Render();journal.GetNode<Button>(name).GrabFocus();
            });
        }
        bool seaKnown=progress.Rubbings!=0||survey.HasFlag(Survey.Fossil)||wind.HasFlag(Station.Fissure)||
            (marks&(NoOoluthProgress.Trace.Spiral|NoOoluthProgress.Trace.Scale))!=0;
        bool townKnown=progress.GalleryNotes!=0;
        bool townReady=progress.CanTraceGalleries&&!progress.GalleryNotes.HasFlag(NoOoluthProgress.Gallery.Compared);
        bool seaReady=progress.CanCompareSea&&!progress.SeaMatched;
        bool convoyKnown=progress.ConvoyNotes!=0||progress.NurserySeen;
        var expeditions=new List<(FieldNote Page,string Title)>();
        if(seaKnown)expeditions.Add((FieldNote.Sea,seaReady?"◆ La mer":"La mer"));
        if(townKnown)expeditions.Add((FieldNote.Galleries,townReady?"◆ La ville":"La ville"));
        if(convoyKnown)expeditions.Add((FieldNote.Convoy,"Le convoi"));
        if(progress.Studies!=0)expeditions.Add((FieldNote.Studies,"Les croquis"));
        int currentExpedition=expeditions.FindIndex(e=>e.Page==fieldNote);
        void Expedition(FieldNote next)
        {
            fieldNote=next;seaOffset=1;seaMismatch=false;
            Render();FocusSea(next==FieldNote.Sea&&seaReady?"RaiseSheet":"BackToTrails");
        }
        if(currentExpedition>=0)
        {
            ActionButton("BackToTrails","Retour aux pistes",406,178,230,()=>
            {
                fieldNote=FieldNote.None;Render();journal.GetNode<Button>("Expeditions").GrabFocus();
            });
            bool single=expeditions.Count==1;
            if(!single)
            {
                var other=expeditions[(currentExpedition+1)%expeditions.Count];
                ActionButton("OtherExpedition","↔ "+other.Title,114,178,256,()=>Expedition(other.Page));
            }
            if(fieldNote==FieldNote.Sea)RenderSea(progress,single);
            else if(fieldNote==FieldNote.Galleries)RenderGalleries(progress,single);
            else if(fieldNote==FieldNote.Studies)RenderStudies(progress,single);
            else RenderConvoy(progress,single);
            return;
        }
        if(fieldNote==FieldNote.Station&&stationKnown)
        {
            Text("PIED DU MASSIF    /    RELEVÉ DE TERRAIN",114,200,550,30,18,ochre);
            Text("Le poste sans sommet",110,231,565,66,44,Ink,true);
            Rule(114,305,ochre);
            void Reading(int y,Station mark,string title,string hint,string finding)
            {
                bool seen=wind.HasFlag(mark);
                Text((seen?"◆  ":"◇  ")+title,115,y,525,39,28,Ink,true);
                Text(seen?finding:hint,118,y+41,525,60,20,ochre);
            }
            Reading(317,Station.Plate,"Au pied des marches","Que mesurent les trois tuyaux ?","« Ciel couvert. » La flèche désigne les flancs.");
            Reading(419,Station.Fissure,"La conduite ouest","Suivre le ruban ou chercher le point d’envol.",
                wind.HasFlag(Station.Veil)?"Le Voile révèle le tuyau. La pierre aspire la poudre à sa base.":"L’air entre par la fissure au ras du sol.");
            Reading(521,Station.Lift,"Le versant est","Rechercher les griffures laissées au décollage.",
                wind.HasFlag(Station.Breath)?"L’air sort en haut. Plus loin, le tuf respire sous les plaques.":"Le planeur se laisse porter par le souffle qui remonte.");
            Reading(623,Station.Repaired,"Le poste","Trouver l’entrée du souffle pour y caler la lamelle.",
                wind.HasFlag(Station.Reported)?"Soria a taillé la pièce. Moteno l’a limée sous l’orage.":"La lamelle vibre. S et M sur le cuivre.");
            Text(wind.HasFlag(Station.Reported)?"La main de Moteno":"Retour par les galeries",837,222,560,64,39,Gold,true);
            if(wind.HasFlag(Station.Repaired))
            {
                journal.AddChild(new TextureRect{Name="StationSketch",Texture=GD.Load<Texture2D>(NoOoluth.StationPlate),
                    Position=new(838,309),Size=new(536,268),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
                Text("« Je cherchais un chemin vers le haut. Eux, ils cherchaient comment rentrer. »",842,604,533,110,23,ivory,true);
            }
            else Text("Pourquoi une ville tournée vers le ciel a-t-elle enterré ses instruments ?",842,338,515,155,27,ivory,true);
            Text(NoOoluth.StationClue(wind),842,715,529,80,20,Gold);
            return;
        }
        if(fieldNote==FieldNote.Bell&&bell!=0)
        {
            bool taken=inventory().Collected(NativePrologueInventory.MaintenanceSite);
            Text("MER DES RACINES    /    PILOTIS",114,200,550,30,18,ochre);
            Text("La cloche d’en dessous",110,231,565,66,44,Ink,true);
            Rule(114,305,ochre);
            void Knot(int y,Bell mark,string title,string clue,string seen)
            {
                bool read=bell.HasFlag(mark);
                Text((read?"◆  ":"◇  ")+title,115,y,525,39,28,Ink,true);
                Text(read?seen:clue,118,y+41,525,60,20,ochre);
            }
            Knot(317,Bell.Striker,"Les Pilotis","D’où part le signal ?",
                bell.HasFlag(Bell.Terrace)?"Trois coups. Sur les Terrasses, l’eau répond au bois.":"Deux bouts de corde, vers les Terrasses et la Voûte.");
            Knot(419,Bell.Below,"Sous l’arche","Chercher le point de chute à l’étage inférieur.",
                bell.HasFlag(Bell.Fibres)?"Le Voile montre la soie sous l’écorce. Le nœud est trempé.":"L’écho revient dans mon dos. Un nœud à trois tours.");
            Knot(521,Bell.Above,"Sur l’arche","Suivre la rampe et se pencher au bord.",
                bell.HasFlag(Bell.Ravine)?"Les gouttes tombent sur le nœud. Le cuivre du ravin retient le fil.":"Les gouttes mènent au nœud du dessous.");
            Knot(623,Bell.Weaver,"La Voûte vivante",bell.HasFlag(Bell.Fled)?"Examiner le fil abandonné.":"Qui manœuvre la corde ?",
                bell.HasFlag(Bell.Held)?"Même le battant bloqué, le Tisseur fait cogner le bois.":"La soie des Tisseurs retend les cordes du chantier.");
            Text(taken?"Le plan des ouvriers":"Les deux étages",837,222,560,64,39,Gold,true);
            if(taken)
            {
                journal.AddChild(new TextureRect{Name="BellSketch",Texture=GD.Load<Texture2D>(NoOoluth.BellPlate),
                    Position=new(838,309),Size=new(536,268),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
                Text("« Au troisième coup, lâcher le panier. Ne jamais descendre chercher la réponse. »",842,604,533,110,23,ivory,true);
            }
            else
            {
                Text(bell.HasFlag(NoOoluthProgress.Answer)?"« Et dire que les ouvriers ont peut-être attendu une réponse humaine pendant des années… »":"« Si le dessous répond, restez en haut. »",842,338,515,155,27,ivory,true);
                Text(bell.HasFlag(NoOoluthProgress.Answer)?"— Satyr":"— Gravé sur un poteau",842,507,505,49,23,Gold,true);
            }
            Text(taken?"Goupille de treuil · La corde rejoint l’abri à l’est.":NoOoluth.BellClue(bell),842,715,529,80,20,Gold);
            return;
        }
        if(fieldNote==FieldNote.Grove&&folds!=0)
        {
            var bag=inventory();
            bool picked=bag.Collected(NativePrologueInventory.HuskSite);
            Text("BOSQUET ÉCARLATE    /    VOILIERS",114,200,550,30,18,ochre);
            Text("Les arbres qui respirent",110,231,565,66,44,Ink,true);
            Rule(114,305,ochre);
            void Plant(int y,Grove mark,string title,string clue,string seen)
            {
                bool read=folds.HasFlag(mark);
                Text((read?"◆  ":"◇  ")+title,115,y,525,39,28,Ink,true);
                Text(read?seen:clue,118,y+41,525,60,20,ochre);
            }
            Plant(317,Grove.Pollen,"La lisière","Suivre le pollen jusqu’à l’empreinte.","Le vent passe. Le pli près de la piste demeure.");
            Plant(419,Grove.Wave,"Les membranes","Sur chaque tige, compter les entailles. Mina peut incliner la branche.","Un trait au cœur, deux à la pointe, trois à l’éventail. La poche s’ouvre.");
            Plant(521,Grove.Thicket,"Le sous-bois","À la sortie sud, guetter la réaction des corolles.","Les fleurs se ferment avant que la troupe ne passe.");
            Plant(623,Grove.Clearing,"Les branches","À l’est, observer le support au pied des Ramures.","Leurs bois détachent la membrane sans entamer les nervures.");
            Text(picked?"L’ouvrière des voiles":"Avant le vent",837,222,560,64,39,Gold,true);
            if(folds==NoOoluthProgress.Harvest)
            {
                journal.AddChild(new TextureRect{Name="GroveSketch",Texture=GD.Load<Texture2D>(NoOoluth.GrovePlate),
                    Position=new(838,309),Size=new(536,268),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
                Text("« J’ai laissé mon couteau dans sa gaine. La forêt m’a donné ma première voile entière. »",842,604,533,110,23,ivory,true);
            }
            else
            {
                Text("« Ne bouge plus. Je veux savoir combien d’arbres nous regardent. »",842,338,515,155,27,ivory,true);
                Text("— Mina",842,494,505,49,23,Gold,true);
            }
            Text(picked?(bag.HasHusk?"Enveloppe intacte · Montrer à Arthur, à l’ouest de la capitale.":"Arthur a doublé les bottes. Elles sont dans le sac."):
                NoOoluth.NextGroveClue(folds),842,715,529,80,20,Gold);
            return;
        }
        if(fieldNote==FieldNote.Survey&&survey!=0)
        {
            bool sight=survey.HasFlag(Survey.Alignment),plateau=survey.HasFlag(Survey.Plateau);
            bool grove=survey.HasFlag(Survey.Grove),carving=survey.HasFlag(Survey.Antlers);
            Text("CRÊTES DE CRAIE    /    ARPENTEURS",114,200,550,30,18,ochre);
            Text("La ligne qui marchait",110,231,565,66,46,Ink,true);
            Rule(114,305,ochre);
            void Entry(int y,string title,string hint)
            {
                Text(title,115,y,525,39,28,Ink,true);
                Text(hint,118,y+41,525,60,20,ochre);
            }
            Entry(317,"Les Vigies",sight?"Les tours et le relief coïncident. Seule la lisière a changé de place.":"Au belvédère, comparer les visées de la table des arpenteurs.");
            Entry(419,"Le Dos blanc",plateau?"Quand les Vélocères s’arrêtent, ils forment une ligne. Beaucoup trop basse.":"Près de l’abri du haut plateau, chercher un piquet entaillé.");
            Entry(521,"La marge du relevé",grove?"À la clairière écarlate, les bois d’une Ramure se confondent avec les branches.":
                carving?"Sous la table, un petit animal gravé porte un arbre sur la tête.":"Un détail sous la table pourrait expliquer les ratures.");
            if(survey.HasFlag(Survey.Fossil))
                Entry(623,"Une autre piste","Même veine dans l’empreinte et la coquille. Comparer les stries au Bassin suspendu.");
            Text(progress.ForestExplained?"Une forêt de bois rouges":"Deux relevés, une dispute",837,222,560,64,39,Gold,true);
            if(progress.ForestExplained)
            {
                journal.AddChild(new TextureRect{Name="SurveySketch",Texture=GD.Load<Texture2D>(NoOoluth.SurveyPlate),
                    Position=new(838,309),Size=new(536,268),ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,MouseFilter=MouseFilterEnum.Ignore});
                Text("« "+NoOoluth.SurveyQuote+" »",842,604,533,122,23,ivory);
                Text("— "+NativeProfile.DisplayName,842,702,533,44,23,Gold,true);
                Text(grove?"Depuis la clairière écarlate, les Vigies sont à l’ouest-nord-ouest.":"Depuis le Dos blanc, les Vigies sont à l’ouest.",
                    842,750,530,61,18,ivory);
            }
            else
            {
                Text("« J’ai repris la mesure au matin. La forêt était à gauche des tours. »",842,340,520,148,27,ivory,true);
                Text("« Et moi à midi. À droite. Cesse de corriger mon relevé. »",842,515,520,148,27,ivory,true);
                Text("Deux écritures, six heures d’écart.",842,707,535,75,20,Gold);
            }
            return;
        }
        if(marks!=0)
        {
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
        if(readingCalf&&tracks!=0)
        {
            Text("CANOPÉE    /    CARNET D’ÉCLAIREUR",114,200,550,30,18,ochre);
            Text("Le sentier des petits",110,231,565,66,46,Ink,true);
            Rule(114,305,ochre);
            void Step(int y,Track mark,string place,string seen,string hint)
            {
                bool read=tracks.HasFlag(mark);
                Text((read?"◆  ":"◇  ")+place,115,y,525,39,28,Ink,true);
                Text(read?seen:hint,118,y+41,525,60,20,ochre);
            }
            Step(317,Track.Roof,"Le Premier toit","Sous la lanterne, une herbe médicinale et un dessin de voyage.","À la Lisière, chercher la lanterne de travers près de l’abri.");
            Step(419,Track.Pool,"La clairière","Les petites empreintes recouvrent celles du meneur.","À la place du dormeur, longer la flaque ou soulever le Voile.");
            Step(521,Track.Fork,"La fourche","Les adultes contournent l’eau par l’est. Les petits vont au nord.","Comparer les deux pistes à la jonction du Bassin et des marais.");
            Step(623,Track.Banks,"Les berges","Les marques ressortent de l’eau. La piste traverse.","Sur la rive sud des Berges, chercher la sortie des petits pas.");
            bool done=progress.DrawingRead;
            Text(done?"À hauteur du petit":"Qui marchait avec eux ?",837,222,560,64,39,Gold,true);
            if(tracks.HasFlag(Track.Roof))
            {
                var art=GD.Load<Texture2D>("res://assets/notebook/sentier-oreanes.webp");
                // A pleat leaves the traveller visible but hides where the hand rests.
                void Panel(string name,Texture2D texture,float x,float width)
                {
                    journal.AddChild(new TextureRect{Name=name,Texture=texture,Position=new(x,296),Size=new(width,280),
                        ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
                        MouseFilter=MouseFilterEnum.Ignore});
                }
                if(done)Panel("CalfSketch",art,838,536);
                else
                {
                    AtlasTexture Fold(float x,float width)=>new(){Atlas=art,
                        Region=new Rect2(x*art.GetWidth(),0,width*art.GetWidth(),art.GetHeight())};
                    Panel("CalfSketch",Fold(0,.59f),885,314);
                    Panel("CalfEdge",Fold(.76f,.24f),1199,128);
                    journal.AddChild(new ColorRect{Position=new(1194,296),Size=new(6,280),
                        Color=new Color("47280866"),MouseFilter=MouseFilterEnum.Ignore});
                }
            }
            else Text("Deux tailles de pas, mais une seule piste. Qui a suspendu les lanternes si bas ?",842,360,516,180,25,ivory);
            string clue=done?"Les éclaireurs de la capitale auraient suivi les familles d’Oréanes. Leurs lanternes restaient visibles à hauteur du dos des petits.":
                tracks.HasFlag(NoOoluthProgress.Crossing)?"De retour au Premier toit, déplier le dessin sous la lanterne.":
                tracks.HasFlag(Track.Thorns)?"Aller-retour · Les adultes rebroussent chemin devant les ronces. Le gué reste fermé en toute saison.":
                "Les grands pas vont-ils vraiment jusqu’à l’autre rive ? Regardons le sens des empreintes.";
            Text(clue,842,586,538,126,22,ivory);
            Text(done?"Une piste traverse si les pas ressortent dans le même sens.":"Un aller-retour laisse deux pistes de sens opposés.",842,718,535,75,20,Gold);
            return;
        }
        if(expeditions.Count>0)
        {
            Text("NO’OOLUTH    /    PISTES",114,194,284,30,18,ochre);
            FieldNote first=townReady?FieldNote.Galleries:seaReady?FieldNote.Sea:
                progress.ConvoyNotes!=0?FieldNote.Convoy:
                townKnown&&!progress.GalleryNotes.HasFlag(NoOoluthProgress.Gallery.Compared)?FieldNote.Galleries:expeditions[0].Page;
            ActionButton("Expeditions",seaReady||townReady?"◆ Expéditions":"Expéditions",420,178,216,()=>Expedition(first));
        }
        else Text("NO’OOLUTH    /    JOURNAL DE TERRAIN",114,200,550,30,18,ochre);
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
        if(notes.Count==0)Text("Tab · Parcourir les choix     Entrée · Valider",116,765,555,32,NativeUi.ShortcutFontSize,ochre);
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
