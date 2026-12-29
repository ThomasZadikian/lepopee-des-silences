using Godot;
using Gallery=NoOoluthProgress.Gallery;
using Sky=NoOoluthWeather.Climate;

public partial class NoOoluth
{
    internal const string GalleryPlate="res://assets/notebook/galeries-basses.webp";
    static readonly Vector2 MooringAt=new(11274,8159),DriftAt=new(11815,6105),
        OutlookAt=new(11495,5208),StepsAt=new(9310,6797);
    static readonly (Gallery Mark,Vector2 At,string Verb)[] GallerySites=[
        (Gallery.Mooring,MooringAt,"Examiner l’amarre argentée"),
        (Gallery.Drift,DriftAt,"Démêler les bois flottés"),
        (Gallery.Outlook,OutlookAt,"Regarder sous les toits"),
        (Gallery.Steps,StepsAt,"Lire le revers de la marche")];
    readonly Dictionary<Gallery,Node2D> galleryInk=[];
    bool comparingGalleries;
    Control? galleryPlan;
    static Gallery CityNotes=>NativeProfile.NoOoluth.GalleryNotes;
    bool GalleryOutside=>SeasonGuidanceUnlocked&&!HotelActive&&!LabActive&&pendingClimate==null;
    bool GalleryExposed(Gallery mark)=>mark!=Gallery.Drift||
        currentClimate==Sky.Storm&&TemporaryCrossingOpen(terrain,"traversee-storm-1");
    void DrawGalleryHint()
    {
        if(!GalleryOutside||!CanExplore||basinNoticeTimer>0)return;
        foreach(var (mark,at,verb) in GallerySites)
            if(SurveyNear(at)&&GalleryExposed(mark))
            {
                string hint=CityNotes.HasFlag(mark)?mark==Gallery.Outlook?"Revoir la ville":"Relire l’indice":verb;
                NativeUi.DrawBubble(hud,new((hud.Size.X-478)/2,hud.Size.Y-128),478,"E · "+hint);
            }
    }
    void RecordGallery(Gallery mark)
    {
        if(!NativeProfile.NoOoluth.ReadGallery(mark))return;
        galleryInk[mark].QueueRedraw();Checkpoint();
    }
    static string GalleryHint()
    {
        if(CityNotes.HasFlag(Gallery.Compared))return "Le tracé est dans le carnet.";
        if(NativeProfile.NoOoluth.CanTraceGalleries)return "Comparons le dessin au bureau de Moteno, au rez-de-chaussée du laboratoire.";
        return "Carnet · Pistes · Expéditions";
    }
    bool InspectGallery(Vector2? click=null)
    {
        if(!GalleryOutside||!CanExplore)return false;
        foreach(var (mark,at,_) in GallerySites)
        {
            if(click is {} point&&point.DistanceTo(at)>86||!SurveyNear(at)||!GalleryExposed(mark))continue;
            StopMovement();arts.CancelContext();basinNoticeTimer=0;
            if(mark==Gallery.Outlook){ReadOutlook();return true;}
            RecordGallery(mark);
            string note=mark switch
            {
                Gallery.Mooring=>"Sous le chanvre, un fil d’argent. Il part vers la Voûte. Il faudrait voir ce que la crue retient au nord.",
                Gallery.Drift=>"Ce même fil traverse les débris. Trois tours autour de chaque branche. Au-dessus des bois, je vois un fanion sur le Flanc est.",
                _=>"Sous la marche, trois tours d’argent. D’ici, la boucle tombe juste au pied des maisons. Je vais en noter la hauteur."
            };
            GroveTalk(mark==Gallery.Steps?"Satyr":"Mina",note+" "+GalleryHint());
            return true;
        }
        return false;
    }

    // The lines belong to the illustration, never to the navigation graph.
    internal enum GalleryLine { Roof, Posts, Reflection, Galleries }
    internal static void DrawGalleryLine(CanvasItem c,Vector2 size,GalleryLine line)
    {
        // Coordinates on the original 1774 x 887 plate.
        Vector2[] path=line switch
        {
            GalleryLine.Roof=>[new(507,521),new(634,466),new(835,413),new(1090,386),new(1316,329),new(1453,338),new(1640,298)],
            GalleryLine.Posts=>[new(551,564),new(782,492),new(950,456),new(1111,432),new(1288,404),new(1453,412),new(1621,382)],
            GalleryLine.Reflection=>[new(588,633),new(788,590),new(994,554),new(1150,531),new(1359,515),new(1492,477)],
            _=>[new(548,600),new(705,559),new(854,520),new(969,502),new(1103,475),new(1268,450),new(1408,454),new(1558,425)]
        };
        for(int i=0;i<path.Length;i++)path[i]*=size/new Vector2(1774,887);
        float w=Mathf.Max(1.7f,size.X/400);
        Color ink=new("241a1ce6"),light=new(line==GalleryLine.Galleries?"ffdf8c":"dcffff");
        c.DrawPolyline(path,ink,w*2.6f,true);c.DrawPolyline(path,light,w,true);
        foreach(var end in new[]{path[0],path[^1]})
        {
            c.DrawCircle(end,w*2.8f,ink);c.DrawArc(end,w*2,0,Mathf.Tau,24,light,w,true);
        }
    }
    static Control ShowGalleryPlate(NativeConversationOverlay host,GalleryLine line,bool choose=false)
    {
        var art=GD.Load<Texture2D>(GalleryPlate);
        var view=new Control{Name="VuePlongeante",Position=new(236,44),Size=new(1200,600),MouseFilter=Control.MouseFilterEnum.Ignore};
        view.Draw+=()=>
        {
            var bounds=new Rect2(Vector2.Zero,view.Size);
            view.DrawRect(bounds.Grow(9),new Color("1c171af5"));
            view.DrawRect(bounds.Grow(4),new Color("e1bf81"),false,2);
            view.DrawTextureRect(art,bounds,false);
            DrawGalleryLine(view,view.Size,line);
        };
        host.AddChild(view);
        if(choose)
            foreach(var value in new[]{GalleryLine.Roof,GalleryLine.Posts,GalleryLine.Reflection})
            {
                var button=host.Choices.GetChild<Button>((int)value);
                void Preview(){line=value;view.QueueRedraw();}
                button.FocusEntered+=Preview;button.MouseEntered+=Preview;
                button.MouseExited+=()=>
                {
                    if(host.IsInsideTree()&&host.GetViewport().GuiGetFocusOwner() is Button b&&b.GetParent()==host.Choices&&b.GetIndex()<3)
                    {line=(GalleryLine)b.GetIndex();view.QueueRedraw();}
                };
            }
        return view;
    }
    void ReadOutlook(string? retry=null)
    {
        if(CityNotes.HasFlag(Gallery.Outlook))
        {
            GroveTalk("Mina","Le bois fait un coude juste au-dessus du puits. "+GalleryHint());
            ShowGalleryPlate(groveDialog!,CityNotes.HasFlag(Gallery.Compared)?GalleryLine.Galleries:GalleryLine.Posts);
            return;
        }
        GroveTalk("Mina",retry??"Le fil est tendu entre deux pieux. Quelle ligne rejoint l’autre rive sans bouger quand l’eau monte ?",
            ("Les toits",()=>ReadOutlook("Les toits changent de pente à chaque maison. Cherche ce qui les porte.")),
            ("Les pilotis",()=>{RecordGallery(Gallery.Outlook);ReadOutlook();}),
            ("Les reflets",()=>ReadOutlook("Une goutte de pluie et la ligne se brise. Regarde un peu plus haut.")),
            ("Repartir",CloseGrove));
        ShowGalleryPlate(groveDialog!,GalleryLine.Roof,true);
    }
    static string[] GalleryDebrief()=>[
        StationFixed?"Le poste chante à nouveau. Ce matin, j’ai entendu votre accord sous mon bureau. Posez le dessin ici.":
            "Le poste se tait encore. Quand j’étais petit, je collais l’oreille au plancher pour l’entendre. Posez le dessin ici.",
        "Votre trait passe derrière le puits… et sous ma chaise. Les galeries basses suivent les pilotis. On y passait les vivres quand l’eau prenait la place.",
        "Trois tours de fil à chaque embranchement. Ma mère me faisait compter les nœuds dans le noir. Au dernier, elle lâchait ma main. On était chez nous."];

    void BuildGalleries()
    {
        foreach(var (mark,at,_) in GallerySites)
        {
            var c=new Node2D{Name="Fil"+mark,Position=at,Visible=false,ZIndex=NoOoluthScenery.ActorDepth(GroundAt(at))-1};
            c.Draw+=()=>PaintGallery(c,mark);
            galleryInk.Add(mark,c);world.AddChild(c);
        }
    }
    void RefreshGalleries()
    {
        foreach(var (mark,at,_) in GallerySites)
        {
            var c=galleryInk[mark];
            c.Visible=GalleryOutside&&Foot.DistanceSquaredTo(at)<1350*1350&&GalleryExposed(mark);
            if(c.Visible&&!reduced&&(mark==Gallery.Drift||!CityNotes.HasFlag(mark)))c.QueueRedraw();
        }
    }
    void PaintGallery(Node2D c,Gallery mark)
    {
        Color dark=new("322328"),oak=new("8d5433"),lit=new("d39d60"),silver=new("deeff8");
        void Timber(Vector2 a,Vector2 b,float width)
        {
            c.DrawLine(a,b,dark,width+4,true);c.DrawLine(a,b,oak,width,true);
            c.DrawLine(a+new Vector2(-2,-2),b+new Vector2(-2,-2),lit,2,true);
        }
        c.DrawSetTransform(new(0,4),0,new(1,.2f));c.DrawCircle(Vector2.Zero,53,new Color("1e21226a"));
        float lift=reduced?0:Mathf.Sin(clock*2)*2;
        c.DrawSetTransform(Vector2.Zero);
        if(mark==Gallery.Drift)
        {
            c.DrawSetTransform(new(0,lift),-.23f);
            for(int i=-1;i<2;i++)Timber(new(-45+i*9,13*i),new(42-i*10,8*i-3),10);
            c.DrawPolyline([new(-15,-13),new(-36,-26),new(-39,-38)],dark,4,true);
            c.DrawPolyline([new(-63,20),new(-33,23),new(1,21),new(30,24)],new Color("d6fdff9a"),2,true);
        }
        else if(mark==Gallery.Steps)
        {
            c.DrawSetTransform(Vector2.Zero,.23f);
            for(int y=-18;y<=18;y+=18)
            {
                c.DrawLine(new(-43,y),new(43,y),new Color("413638cf"),8,true);
                c.DrawLine(new(-43,y-3),new(43,y-3),new Color("c19d76"),2,true);
            }
        }
        else
        {
            int h=mark==Gallery.Outlook?61:31;
            Timber(new(-32,-h+6),new(32,-h+10),9);
            foreach(int x in new[]{-32,32})
            {
                Timber(new(x,0),new(x,-h),14);
                c.DrawCircle(new(x,-h),7,lit);c.DrawCircle(new(x,-h),4,oak);
            }
            if(mark==Gallery.Outlook)
            {
                Timber(new(-32,-h),new(-32,-100),4);
                c.DrawColoredPolygon([new(-31,-99),new(4,-95),new(20,-88),new(-2,-89),new(-31,-82)],new Color("da8829"));
            }
            c.DrawSetTransform(new(0,-h+13));
        }
        Vector2[] thread=[new(-53,-3),new(-24,0),new(20,1),new(48,-6)];
        c.DrawPolyline(thread,dark,5,true);c.DrawPolyline(thread,silver,2,true);
        for(int i=-1;i<=1;i++)c.DrawLine(new(5*i-3,-8),new(5*i+2,9),silver,2,true);
        if(!reduced&&!CityNotes.HasFlag(mark))
        {
            float t=(clock*.43f)%1;
            c.DrawCircle(new(-39+78*t,0),4,new Color(Colors.White,Mathf.Sin(t*Mathf.Pi)));
        }
    }
}
