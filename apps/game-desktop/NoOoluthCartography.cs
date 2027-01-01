using Godot;

/// <summary>
/// A single observed atlas for both cartographic views. Terrain/quest systems provide
/// route and event facts; this layer never grants traversal or invents discoveries.
/// The painting is static: a small persisted mask, not a modified map texture,
/// records what the explorers now know. No display name is used as a saved key.
/// </summary>
internal sealed partial class NoOoluthCartography : Node
{
    internal const int Columns=64, Rows=48, CellCount=Columns*Rows;
    internal enum Access { Open, Temporary, Closed, Unknown }
    internal sealed record Region(string Id,string Name,Vector2 World,Vector2? AtlasUv=null,bool ShowLabel=true,string? GroupId=null);
    internal sealed record Route(string Id,Vector2[] Points,Access State=Access.Open);
    internal sealed record EventMarker(string Id,string Name,Vector2 World,bool Known,string? RegionId=null,Access State=Access.Open,string? QuestGlyph=null,bool QuestFollowed=false);

    static readonly Vector2 Canvas=new(1672,941);
    static readonly Color Gold=new("caad78"), Text=new("f6e8cc"), Muted=new("a9a9a0");
    static readonly Color Dark=new("121925");
    const string AtlasPath="res://assets/noooluth/atlas.webp";
    readonly bool[] revealed=new bool[CellCount];
    readonly HashSet<string> discovered=new(StringComparer.Ordinal);
    readonly record struct Calibrated(Vector2 World,Vector2 Uv);
    Calibrated[] calibration=[];
    int[] triangles=[];
    Region[] regions=[];
    Route[] routes=[];
    EventMarker[] events=[],questEvents=[];
    string? activeQuest;
    internal Func<Vector2[]>? QuestRouteProvider;
    internal Action<string>? QuestSelectedFromMap;
    Vector2[] questRoute=[];
    int questFilter;
    Button? questFilterButton,namesButton;
    Label? mapSubtitle,questHover;
    internal Func<Vector2,string>? PlaceResolver;
    int nameMode; // 0: régions, 1: lieux, 2: peinture sans texte
    Control? questSidebar;
    IReadOnlyList<QuestEntry> questEntries=[];
    Label? questTitle,questDetail,questState;
    internal void SetQuestEvents(IReadOnlyList<EventMarker> current,string? active,IReadOnlyList<QuestEntry>? entries=null)
    {
        var next=current.Where(q=>q.Known&&Finite(q.World)&&q.QuestGlyph!=null).ToArray();
        questEntries=entries??[];
        RefreshQuestSidebar();
        if(questEvents.SequenceEqual(next)&&activeQuest==active)return;
        questEvents=next;activeQuest=active;RefreshQuestSidebar();QueueMaps();
        if(full!=null)foreach(var legend in full.GetChildren().OfType<Legend>())legend.QueueRedraw();
    }
    IEnumerable<EventMarker> DisplayEvents(bool compact)=>events.Concat(questEvents.Where(m=>
        !TutorialActive&&(compact?m.QuestFollowed||m.QuestGlyph=="!":questFilter==0||questFilter==1&&m.QuestFollowed||questFilter==2&&m.Id==activeQuest)));
    void CycleQuestFilter()
    {
        questFilter=(questFilter+1)%3;
        questFilterButton!.Text="Quêtes : "+new[]{"Toutes","Suivies","Sélectionnée"}[questFilter];
        SelectMarker(null);QueueMaps();
    }
    internal string? SelectedMarker {get;private set;}
    internal void CycleNames()
    {
        nameMode=(nameMode+1)%3;
        if(namesButton!=null)namesButton.Text="Noms : "+new[]{"Régions","Lieux","Aucun"}[nameMode];
        QueueMaps();
    }
    internal int NameMode=>nameMode;
    internal sealed record AtlasName(string Id,string Text,Vector2 Uv,float Angle,bool Major);
    internal AtlasName[] NamesForAtlas()
    {
        if(nameMode==2)return [];
        var result=new List<AtlasName>();
        if(nameMode==0)
        {
            foreach(var anchor in NoOoluthAtlasNames.Regions)
            {
                if(!discovered.Contains(anchor.Id))continue;
                var known=regions.Where(r=>(r.GroupId??r.Id)==anchor.Id&&VisibleUv(Project(r.World)))
                    .OrderBy(r=>Project(r.World).DistanceSquaredTo(anchor.Uv)).FirstOrDefault();
                if(known==null)continue;
                // The authored title stays fixed when the centre is known; on
                // a partially discovered map, place it on an observed sector.
                var uv=VisibleUv(anchor.Uv)?anchor.Uv:Project(known.World);
                result.Add(new(anchor.Id,NoOoluthProgress.RegionName(anchor.Id),uv,anchor.Angle,true));
            }
        }
        else
        {
            foreach(var r in regions.Where(r=>!string.IsNullOrWhiteSpace(r.Name)&&(r.GroupId!=null||r.ShowLabel)))
            {
                var uv=Project(r.World);if(!VisibleUv(uv)||!discovered.Contains(r.GroupId??r.Id))continue;
                result.Add(new(r.Id,NoOoluthAtlasNames.Local(r.Id,r.Name),uv,0,false));
            }
        }
        return result.ToArray();
    }
    string? KnownPlace(Vector2 world)
    {
        if(!IsObserved(world))return null;
        var local=regions.OrderBy(r=>r.World.DistanceSquaredTo(world)).FirstOrDefault();
        if(local==null||!discovered.Contains(local.GroupId??local.Id))return null;
        return PlaceResolver?.Invoke(world)??NoOoluthAtlasNames.Local(local.Id,local.Name);
    }
    void SelectMarker(string? id)
    {
        if(id==SelectedMarker)return;
        SelectedMarker=id;
        atlas?.Refresh();RefreshQuestSidebar();
    }
    Vector2 extent=Vector2.One, playerUv;
    string regionId="";
    ImageTexture? mask;
    Texture2D? art;
    CanvasLayer? layer;
    Control? surfaceRoot,full;
    MapSurface? mini,atlas;
    Button? miniButton,close,shoreButton;
    bool showShore;
    internal bool ShoreLayer=>showShore&&!TutorialActive&&NativeProfile.NoOoluth.HasShoreLayer;
    void ToggleShore()
    {
        if(!IsOpen||TutorialActive||!NativeProfile.NoOoluth.HasShoreLayer)return;
        showShore=!showShore;
        shoreButton!.Text=showShore?"E · Masquer le rivage":"E · Rivage ancien";
        atlas!.Refresh();
    }
    bool configured,cinematic,hasLocation,interactionLocked;
    int maskRevision;
    NativeConversationOverlay? tutorial;
    Action? tutorialDone;
    int tutorialPage;
    string[] tutorialPages=[];
    internal bool TutorialActive=>tutorialDone!=null;
    static string[] TutorialText=>[
        "Votre carte se dessine automatiquement à mesure que vous explorez. Les parties encore inconnues restent masquées. Vos découvertes précédentes sont conservées.",
        "Votre position est indiquée par le point doré. Les lieux et événements importants apparaissent sur la carte lorsque vous les découvrez. La légende distingue les passages ouverts, temporaires, fermés ou inconnus.",
        "Les saisons modifient certains chemins. La carte et la mini-carte actualisent les passages connus sans effacer vos découvertes. Revenez dans les lieux déjà visités pour découvrir de nouvelles voies.",
        $"La mini-carte se trouve en haut à droite pendant l’exploration. Cliquez dessus, utilisez la touche {GameControls.Label(GameControls.Map)} ou choisissez Carte dans le menu pour consulter cet atlas à tout moment.",
        $"Le registre en bas à droite affiche vos objectifs. Avec {GameControls.QuestKey}, ouvrez le journal. Chaque quête ajoutée est suivie automatiquement ; défilez le registre et sélectionnez une quête pour repérer son objectif connu sur la carte."
    ];
    internal int[] ExploredCells=>Enumerable.Range(0,CellCount).Where(i=>revealed[i]).ToArray();
    internal string[] DiscoveredRegions=>discovered.Order(StringComparer.Ordinal).ToArray();
    internal bool IsOpen=>full?.Visible==true;
    internal int RevealRevision=>maskRevision;
    internal Access? RouteAccess(string id)=>routes.FirstOrDefault(r=>r.Id==id)?.State;
    internal Access? EventAccess(string id)=>events.Concat(questEvents).FirstOrDefault(e=>e.Id==id)?.State;

    internal void Configure(Vector2 worldExtent,IReadOnlyList<Region> knownRegions,
        IReadOnlyList<Route> knownRoutes,IEnumerable<int>? exploredCells=null,
        IEnumerable<string>? discoveredRegions=null,string? atlasPath=null)
    {
        if(configured) throw new InvalidOperationException("La carte de No’Ooluth est déjà initialisée.");
        if(!Finite(worldExtent)||worldExtent.X<=0||worldExtent.Y<=0)
            throw new InvalidDataException("Dimensions cartographiques invalides.");
        extent=worldExtent;
        regions=knownRegions.Where(r=>!string.IsNullOrWhiteSpace(r.Id)&&Finite(r.World)).ToArray();
        BuildCalibration();
        foreach(var i in exploredCells??[]) if(i>=0&&i<CellCount) revealed[i]=true;
        foreach(var id in discoveredRegions??[]) if(!string.IsNullOrWhiteSpace(id)) discovered.Add(id);
        routes=CleanRoutes(knownRoutes);
        string atlasFile=atlasPath??AtlasPath;
        if(!ResourceLoader.Exists(atlasFile))
            throw new InvalidDataException($"Le fond peint de No’Ooluth manque : {atlasFile}");
        art=GD.Load<Texture2D>(atlasFile);
        mask=ImageTexture.CreateFromImage(MakeMaskImage());
        configured=true;
        BuildUi();
    }

    static bool Finite(Vector2 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y);
    static Vector2 ClampUv(Vector2 p)=>p.Clamp(Vector2.Zero,Vector2.One);
    void BuildCalibration()
    {
        // Delaunay triangles interpolate exact authored anchors. Include world corners,
        // unless an authored anchor already occupies that point. With no anchors,
        // the transform is simply extent-normalized. Apply it to every map symbol.
        List<Calibrated> points=[];
        foreach(var r in regions)
            if(r.AtlasUv is {} uv&&Finite(uv)&&r.World==r.World.Clamp(Vector2.Zero,extent)
                &&!points.Any(c=>c.World.IsEqualApprox(r.World)))
                points.Add(new(r.World,ClampUv(uv)));
        foreach(var uv in new Vector2[]{Vector2.Zero,Vector2.Right,Vector2.Down,Vector2.One})
        {
            var p=uv*extent;
            if(!points.Any(c=>c.World.IsEqualApprox(p))) points.Add(new(p,uv));
        }
        // Triangulate in normalized coordinates to keep a long world extent from
        // weighting one axis more heavily than the other.
        calibration=points.ToArray();
        triangles=Geometry2D.TriangulateDelaunay(points.Select(p=>p.World/extent).ToArray());
    }
    internal Vector2 Project(Vector2 world)
    {
        if(!Finite(world)) return Vector2.Zero;
        world=world.Clamp(Vector2.Zero,extent);
        var p=world/extent;
        for(int i=0;i+2<triangles.Length;i+=3)
        {
            var a=calibration[triangles[i]];
            var b=calibration[triangles[i+1]];
            var c=calibration[triangles[i+2]];
            var x=a.World/extent;var y=b.World/extent;var z=c.World/extent;
            var u=y-x;var v=z-x;var d=p-x;
            float denom=u.Cross(v);
            if(Mathf.Abs(denom)<.000001f)continue;
            float w1=d.Cross(v)/denom,w2=u.Cross(d)/denom,w0=1-w1-w2;
            if(w0>=-.00001f&&w1>=-.00001f&&w2>=-.00001f)
                return ClampUv(a.Uv*w0+b.Uv*w1+c.Uv*w2);
        }
        return ClampUv(p);
    }

    static Route[] CleanRoutes(IEnumerable<Route> source)
        =>source.Where(r=>!string.IsNullOrWhiteSpace(r.Id)&&r.Points is {Length:>=2}
            &&r.Points.All(Finite)).Select(r=>r with{Points=r.Points.ToArray()}).ToArray();
    internal void SetRoutes(IReadOnlyList<Route> current)
    {
        routes=CleanRoutes(current);
        QueueMaps();
    }
    internal string? PinnedMarker {get;private set;}
    internal void SetEvents(IReadOnlyList<EventMarker> current,string? pin=null)
    {
        events=current.Where(e=>e.Known&&!string.IsNullOrWhiteSpace(e.Id)&&Finite(e.World)).ToArray();
        PinnedMarker=pin!=null&&events.Any(m=>m.Id==pin&&EventVisible(m))?pin:null;
        if(full!=null)foreach(var legend in full.GetChildren().OfType<Legend>())legend.QueueRedraw();
        QueueMaps();
    }

    internal void UpdateLocation(Vector2 foot,string stableRegionId)
    {
        if(!configured||!Finite(foot))return;
        var uv=Project(foot);
        bool changed=!hasLocation||!playerUv.IsEqualApprox(uv);
        playerUv=uv;hasLocation=true;
        regionId=stableRegionId??"";
        if(regionId.Length>0)changed|=discovered.Add(regionId);

        // Cells in the painted atlas, not blocks in the playable terrain.
        // Reveal a small near field at actual traversed positions only.
        // The narrow feather remains a presentation effect, never a discovery.
        const float radius=3.9f;
        float px=uv.X*Columns,py=uv.Y*Rows;
        int x0=Math.Max(0,(int)Mathf.Floor(px-radius)),x1=Math.Min(Columns-1,(int)Mathf.Floor(px+radius));
        int y0=Math.Max(0,(int)Mathf.Floor(py-radius)),y1=Math.Min(Rows-1,(int)Mathf.Floor(py+radius));
        bool newCell=false;
        for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
        {
            if(new Vector2(x+.5f-px,y+.5f-py).LengthSquared()>radius*radius)continue;
            int k=y*Columns+x;
            if(!revealed[k]){revealed[k]=true;newCell=true;}
        }
        int own=Cell(uv);
        if(!revealed[own]){revealed[own]=true;newCell=true;}
        if(newCell)
        {
            mask!.Update(MakeMaskImage());
            maskRevision++;
        }
        if(changed||newCell)QueueMaps();
    }

    // Used only by the isolated developer gallery, never campaign progression.
    internal void RevealAllForPreview()
    {Array.Fill(revealed,true);discovered.UnionWith(regions.Select(r=>r.Id));mask!.Update(MakeMaskImage());maskRevision++;QueueMaps();}

    static int Cell(Vector2 uv)
        =>Math.Clamp((int)(uv.Y*Rows),0,Rows-1)*Columns+
          Math.Clamp((int)(uv.X*Columns),0,Columns-1);
    bool VisibleUv(Vector2 uv)=>uv.X>=0&&uv.Y>=0&&uv.X<=1&&uv.Y<=1&&revealed[Cell(uv)];
    internal bool SameObservedCell(Vector2 a,Vector2 b)
    {
        var u=Project(a);var v=Project(b);
        return VisibleUv(u)&&VisibleUv(v)&&Cell(u)==Cell(v);
    }
    internal bool IsObserved(Vector2 world)=>Finite(world)&&VisibleUv(Project(world));
    internal bool EventVisible(EventMarker marker)
        =>marker.Known&&(marker.RegionId is null||discovered.Contains(marker.RegionId))&&IsObserved(marker.World);
    internal bool RouteVisible(Vector2 world)=>IsObserved(world);
    Image MakeMaskImage()
    {
        var pixels=new byte[CellCount*4];
        for(int i=0;i<CellCount;i++)
        {
            var c=revealed[i]?(byte)255:(byte)0;
            pixels[i*4]=pixels[i*4+1]=pixels[i*4+2]=c;pixels[i*4+3]=255;
        }
        return Image.CreateFromData(Columns,Rows,false,Image.Format.Rgba8,pixels);
    }

    internal void RefreshPreferences()
    {
        if(miniButton!=null)miniButton.TooltipText=$"Carte de No’Ooluth ({GameControls.Label(GameControls.Map)})";
        if(full!=null)foreach(var legend in full.GetChildren().OfType<Legend>())legend.QueueRedraw();
        QueueMaps();
    }
    void QueueMaps()
    {
        mini?.Refresh();atlas?.Refresh();
    }
    void BuildUi()
    {
        layer=new CanvasLayer{Name="CartographieNoOoluth",Layer=8};
        AddChild(layer);
        surfaceRoot=new Control{Name="AtlasEtMinicarte",MouseFilter=Control.MouseFilterEnum.Ignore};
        layer.AddChild(surfaceRoot);
        surfaceRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        mini=new MapSurface(this,true){Name="MinicarteNord",Position=HorizonExplorationLayout.MiniMap.Position,Size=HorizonExplorationLayout.MiniMap.Size,
            MouseFilter=Control.MouseFilterEnum.Ignore};
        surfaceRoot.AddChild(mini);
        // The transparent button catches a real click without changing the map's
        // aesthetic. It cannot steal arrow-key input during ordinary movement.
        miniButton=new Button{Name="OuvrirCarte",Position=mini.Position,Size=mini.Size,
            Flat=true,FocusMode=Control.FocusModeEnum.None, MouseDefaultCursorShape=Control.CursorShape.PointingHand,
            TooltipText=$"Carte de No’Ooluth ({GameControls.Label(GameControls.Map)})"};
        var blank=new StyleBoxEmpty();
        foreach(string name in new[]{"normal","hover","pressed","focus","disabled"})
            miniButton.AddThemeStyleboxOverride(name,blank);
        miniButton.Pressed+=OpenMap;surfaceRoot.AddChild(miniButton);

        full=new Control{Name="CarteRegionale",MouseFilter=Control.MouseFilterEnum.Stop};
        surfaceRoot.AddChild(full);
        full.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var dim=new ColorRect{Color=new("080c14f5"),MouseFilter=Control.MouseFilterEnum.Ignore};
        full.AddChild(dim);dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // The painted sheet has its actual aspect ratio. Leave breathable area
        // for the title and the very small legend, not a separate busy sidebar.
        float aspect=art!.GetWidth()/(float)art.GetHeight();
        var available=new Vector2(1450,748);
        float width=Mathf.Min(available.X,available.Y*aspect);
        float height=width/aspect;
        atlas=new MapSurface(this,false){Name="CartePeinte",Position=new((Canvas.X-width)/2,100),
            Size=new(width,height),MouseFilter=Control.MouseFilterEnum.Ignore};
        full.AddChild(atlas);

        var heading=Label("Atlas de No’Ooluth",new(474,14),new(724,48),42,Gold,Veilles.Title);
        full.AddChild(heading);
        mapSubtitle=Label("Carnet des explorateurs",new(474,62),new(724,24),17,Muted,ThemeDB.FallbackFont);
        full.AddChild(mapSubtitle);
        shoreButton=new Button{Name="RivageAncien",Text="E · Rivage ancien",Position=new(42,22),Size=new(295,46)};
        NativeUi.StyleButton(shoreButton);shoreButton.AddThemeFontSizeOverride("font_size",21);
        shoreButton.Pressed+=ToggleShore;full.AddChild(shoreButton);
        close=new Button{Name="FermerCarte",Text="Fermer  ×",Position=new(1465,22),
            Size=new(175,46),CustomMinimumSize=new(175,46),FocusMode=Control.FocusModeEnum.All};
        NativeUi.StyleButton(close);close.AddThemeFontSizeOverride("font_size",21);
        close.Pressed+=CloseMap;full.AddChild(close);
        questFilterButton=NativeUi.ExplorationButton("Quêtes : Toutes",new Rect2(42,72,270,31),CycleQuestFilter,17);
        full.AddChild(questFilterButton);
        namesButton=NativeUi.ExplorationButton("Noms : Régions",new Rect2(324,72,218,31),CycleNames,17);
        full.AddChild(namesButton);
        questSidebar=new Control{Name="Objectifs",Position=new(1300,105),Size=new(340,735),MouseFilter=Control.MouseFilterEnum.Ignore};
        full.AddChild(questSidebar);
        questSidebar.Draw+=()=>QuestUi.Frame(questSidebar,new Rect2(Vector2.Zero,questSidebar.Size));
        questSidebar.AddChild(Label("Quêtes",new(16,12),new(308,53),36,Gold,Veilles.Title));
        Label Body(string title,Vector2 at,Vector2 size,int fs,Color color,Font font)
        {
            var label=Label(title,at,size,fs,color,font);
            label.HorizontalAlignment=HorizontalAlignment.Left;label.AutowrapMode=TextServer.AutowrapMode.WordSmart;
            questSidebar.AddChild(label);return label;
        }
        questState=Body("",new(20,86),new(300,42),17,Gold,ThemeDB.FallbackFont);
        questTitle=Body("",new(20,130),new(300,90),31,Text,Veilles.Title);
        questDetail=Body("",new(20,234),new(300,200),20,Text,ThemeDB.FallbackFont);
        questHover=Body("",new(20,441),new(300,58),17,Gold,ThemeDB.FallbackFont);
        Body("REPÈRES DES QUÊTES",new(20,510),new(300,32),17,Gold,ThemeDB.FallbackFont);
        Body("!  Quête disponible\n?  Quête à rendre\n◆  Objectif sélectionné\n◇  Autre objectif connu\n…  Saison requise",new(20,555),new(300,168),18,Text,ThemeDB.FallbackFont);
        questSidebar.Hide();
        full.AddChild(new Legend(this){Position=new(0,857),Size=new(Canvas.X,80),MouseFilter=Control.MouseFilterEnum.Ignore});
        full.Hide();
        QueueMaps();
    }

    static Label Label(string value,Vector2 position,Vector2 size,int fontSize,Color color,Font font)
    {
        var label=new Label{Text=value,Position=position,Size=size,HorizontalAlignment=HorizontalAlignment.Center,
            MouseFilter=Control.MouseFilterEnum.Ignore};
        label.AddThemeColorOverride("font_color",color);
        label.AddThemeColorOverride("font_shadow_color",new("0c111c"));
        label.AddThemeConstantOverride("shadow_offset_x",1);
        label.AddThemeConstantOverride("shadow_offset_y",2);
        label.AddThemeFontOverride("font",font);
        label.AddThemeFontSizeOverride("font_size",fontSize);
        return label;
    }

    void RefreshQuestSidebar()
    {
        if(questSidebar==null||atlas==null||art==null)return;
        bool visible=questEntries.Count>0&&!TutorialActive;
        questSidebar.Visible=visible;
        // Reserve space for the register without cropping or stretching the painting.
        float aspect=art.GetWidth()/(float)art.GetHeight();
        float width=Mathf.Min(visible?1210:1450,748*aspect);
        atlas.Size=new(width,width/aspect);
        atlas.Position=new(visible?42+(1210-width)*.5f:(Canvas.X-width)*.5f,100);
        var hovered=DisplayEvents(false).FirstOrDefault(m=>m.Id==SelectedMarker&&EventVisible(m));
        string? hover=hovered==null?null:hovered.Name+(hovered.State==Access.Closed?" · indisponible":"");
        if(mapSubtitle!=null)mapSubtitle.Text=!visible&&hover!=null?hover:"Carnet des explorateurs";
        if(!visible)return;
        if(questHover!=null)questHover.Text=hover==null?"":"Repère : "+hover;
        QuestEntry? q=questEntries.FirstOrDefault(x=>"quest-"+x.Id==SelectedMarker)
            ??questEntries.FirstOrDefault(x=>"quest-"+x.Id==activeQuest)??questEntries.FirstOrDefault();
        if(q==null)return;
        questState!.Text=(activeQuest=="quest-"+q.Id?"◆ SUIVIE · ":"")+q.Status.ToUpperInvariant();
        questTitle!.Text=q.Title;
        questDetail!.Text=q.Objective+(q.Condition==null?"":"\n\n"+q.Condition)+
            (q.Destination==null||!IsObserved(q.Destination.Value)?"\n\nLe lieu exact reste à découvrir.":KnownPlace(q.Destination.Value) is {} place?"\n\nLieu : "+place:"");
    }

    internal void OpenMap()
    {
        if(!configured||cinematic||interactionLocked||IsOpen)return;
        shoreButton!.Visible=NativeProfile.NoOoluth.HasShoreLayer;
        questFilterButton!.Visible=questEvents.Length>0;namesButton!.Show();
        SelectMarker(null);RefreshQuestSidebar();questRoute=QuestRouteProvider?.Invoke()??[];full!.Show();mini!.Hide();miniButton!.Hide();
        close!.GrabFocus();atlas!.Refresh();
    }
    internal void OpenTutorial(Action done)
    {
        if(TutorialActive)return;
        HideForCinematic(false);OpenMap();
        if(!IsOpen)throw new InvalidOperationException("Carte indisponible pour le tutoriel.");
        shoreButton!.Hide();questFilterButton!.Hide();namesButton!.Hide();tutorialDone=done;RefreshQuestSidebar();tutorialPage=0;tutorialPages=TutorialText.SelectMany(NativeUi.Paginate).ToArray();close!.Hide();
        if(tutorial==null)
        {
            tutorial=new NativeConversationOverlay(Canvas);
            full!.AddChild(tutorial);
            tutorial.GuiInput+=e=>{if(e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left})AdvanceTutorial();};
        }
        PresentTutorial();tutorial.Show();
    }
    void PresentTutorial(){foreach(var n in full!.GetChildren().OfType<Legend>())n.QueueRedraw();tutorial!.Present("Carte et mini-carte · "+(tutorialPage+1)+"/"+tutorialPages.Length,tutorialPages[tutorialPage],"Entrée / clic · Continuer",null,false);}
    internal void AdvanceTutorial()
    {
        if(!TutorialActive)return;
        if(++tutorialPage<tutorialPages.Length){PresentTutorial();return;}
        var done=tutorialDone;tutorialDone=null;tutorial!.Hide();close!.Show();foreach(var n in full!.GetChildren().OfType<Legend>())n.QueueRedraw();CloseMap();done!();
    }
    internal void CloseMap()
    {
        if(!IsOpen||TutorialActive)return;
        close!.ReleaseFocus();full!.Hide();
        mini!.Visible=!cinematic;miniButton!.Visible=!cinematic;
    }
    internal void ToggleMap(){if(IsOpen)CloseMap();else OpenMap();}
    internal void HideForCinematic(bool hidden)
    {
        if(cinematic==hidden)return;
        cinematic=hidden;
        if(hidden)CloseMap();
        if(mini is not null)mini.Visible=!hidden&&!IsOpen;
        if(miniButton is not null)miniButton.Visible=!hidden&&!IsOpen;
    }
    internal void LockInteraction(bool locked){interactionLocked=locked;if(locked)CloseMap();}
    public override void _Input(InputEvent e)
    {
        if(IsOpen&&!TutorialActive&&e is InputEventMouseMotion motion&&motion.Relative.LengthSquared()>0)
            SelectMarker(atlas!.MarkerAtPointer());
        if(IsOpen&&!TutorialActive&&e is InputEventMouseButton{Pressed:true,ButtonIndex:MouseButton.Left}&&
            atlas!.MarkerAtPointer() is {} click&&questEvents.Any(q=>q.Id==click&&q.QuestGlyph!="!"))
        {
            SelectMarker(click);QuestSelectedFromMap?.Invoke(click["quest-".Length..]);
            questRoute=QuestRouteProvider?.Invoke()??[];QueueMaps();
            GetViewport().SetInputAsHandled();return;
        }
        if(!configured||cinematic||interactionLocked||e is not InputEventKey{Pressed:true,Echo:false} k)return;
        if(TutorialActive)
        {
            if(GameControls.Advance(k))AdvanceTutorial();
            GetViewport().SetInputAsHandled();return;
        }
        if(IsOpen&&GameControls.Interact(k)&&shoreButton!.Visible){ToggleShore();GetViewport().SetInputAsHandled();return;}
        if(IsOpen&&k.IsActionPressed(GameControls.Cycle))
        {
            var ids=atlas!.VisibleEvents().Select(m=>m.Id).ToArray();
            if(ids.Length>0)
            {
                int i=Array.IndexOf(ids,SelectedMarker);
                SelectMarker(ids[i<0?(k.ShiftPressed?ids.Length-1:0):(i+(k.ShiftPressed?-1:1)+ids.Length)%ids.Length]);
            }
            GetViewport().SetInputAsHandled();return;
        }
        if(k.IsActionPressed(GameControls.Map)){ToggleMap();GetViewport().SetInputAsHandled();}
        else if(IsOpen&&k.IsActionPressed(GameControls.Cancel)){CloseMap();GetViewport().SetInputAsHandled();}
    }

    // One control renders both maps from the same material and projection.
    // Only its source window and circle clipping differ.
    internal static bool DashVisible(Access state,int phase)=>state switch
    {
        Access.Temporary=>phase%6<4,
        Access.Closed=>phase%4<2,
        Access.Unknown=>phase%5==0,
        _=>true
    };
    sealed partial class MapSurface : Control
    {
        readonly NoOoluthCartography owner;
        readonly bool compact;
        readonly TextureRect painting;
        readonly ShaderMaterial material;
        readonly Overlay symbols;
        Vector2 start,span=Vector2.One;
        static readonly Shader RevealShader=new(){Code="""
            shader_type canvas_item;
            render_mode unshaded;
            uniform sampler2D reveal_mask : filter_linear, repeat_disable;
            uniform vec2 source_start=vec2(0.0);
            uniform vec2 source_span=vec2(1.0);
            uniform bool circular=false;
            void fragment(){
                vec2 mapped=source_start+UV*source_span;
                vec2 sample_uv=clamp(mapped,vec2(0.0),vec2(1.0));
                float onmap=step(0.0,mapped.x)*step(0.0,mapped.y)*step(mapped.x,1.0)*step(mapped.y,1.0);
                float know=texture(reveal_mask,sample_uv).r*onmap;
                float grain=fract(sin(dot(floor(sample_uv*vec2(976.0,651.0)),vec2(12.9898,78.233)))*43758.5453);
                float shown=smoothstep(.04,.96,know);
                vec3 paper=mix(vec3(.048,.071,.105),vec3(.077,.102,.136),grain*.36+.25*sin(sample_uv.y*19.0));
                vec3 pigment=texture(TEXTURE,sample_uv).rgb;
                vec3 color=mix(paper,pigment,shown);
                float alpha=1.0;
                if(circular){
                    alpha=1.0-smoothstep(.485,.5,length(UV-vec2(.5)));
                    float vignette=smoothstep(.29,.50,length(UV-vec2(.5)));
                    color*=1.0-vignette*.27;
                }
                COLOR=vec4(color,alpha);
            }
            """};
        internal MapSurface(NoOoluthCartography owner,bool compact)
        {
            this.owner=owner;this.compact=compact;
            material=new ShaderMaterial{Shader=RevealShader};
            material.SetShaderParameter("reveal_mask",owner.mask!);
            material.SetShaderParameter("circular",compact);
            painting=new TextureRect{Texture=owner.art,ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.Scale,TextureFilter=TextureFilterEnum.Linear,
                Material=material,MouseFilter=MouseFilterEnum.Ignore};
            AddChild(painting);painting.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            symbols=new Overlay(this){MouseFilter=MouseFilterEnum.Ignore};
            AddChild(symbols);symbols.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            Refresh();
        }
        internal void Refresh()
        {
            if(compact)
            {
                // A fixed north-up window follows the Porteur. Multiply the
                // vertical span by the texture aspect to preserve isotropic scale.
                float aspect=owner.art!.GetWidth()/(float)owner.art.GetHeight();
                span=new(.18f,.18f*aspect);
                start=owner.playerUv-span*.5f;
            }
            material.SetShaderParameter("source_start",start);
            material.SetShaderParameter("source_span",span);
            symbols.QueueRedraw();
        }
        float MarkerSize(EventMarker marker)=>marker.QuestGlyph switch
        {
            "!" or "?"=>compact?8:14,
            not null=>compact?7:11,
            _=>compact?5:9
        };
        internal IEnumerable<EventMarker> VisibleEvents()=>owner.DisplayEvents(compact).Where(m=>owner.EventVisible(m)
            &&InViewport(ToScreen(owner.Project(m.World)),MarkerSize(m)+2));
        internal string? MarkerAtPointer()
        {
            var at=GetLocalMousePosition();
            return VisibleEvents().Select(m=>(m.Id,IsQuest:m.QuestGlyph!=null,Dist:at.DistanceSquaredTo(ToScreen(owner.Project(m.World))),Radius:Math.Max(18,MarkerSize(m)+6)))
                .Where(m=>m.Dist<=m.Radius*m.Radius).OrderBy(m=>m.Dist).ThenByDescending(m=>m.IsQuest).FirstOrDefault().Id;
        }
        Vector2 ToScreen(Vector2 uv)=>(uv-start)/span*Size;
        bool InViewport(Vector2 point,float inset=0)
        {
            if(compact)return point.DistanceSquaredTo(Size*.5f)<Mathf.Pow(Size.X*.5f-inset,2);
            return new Rect2(Vector2.One*inset,Size-Vector2.One*inset*2).HasPoint(point);
        }
        bool SegmentClip(ref Vector2 a,ref Vector2 b)
        {
            // Clip each little route segment at the real minimap circle; no
            // overdraw on the frame, unlike a rectangular ClipContents mask.
            if(!compact)return InViewport(a)&&InViewport(b);
            var d=b-a;var f=a-Size*.5f;
            float radius=Size.X*.5f-3f;
            float A=d.Dot(d), B=2*f.Dot(d), C=f.Dot(f)-radius*radius;
            if(A<.00001f)return InViewport(a,3);
            float det=B*B-4*A*C;
            if(det<0)return false;
            float root=Mathf.Sqrt(Mathf.Max(0,det));
            float first=Mathf.Max(0,(-B-root)/(2*A)),last=Mathf.Min(1,(-B+root)/(2*A));
            if(last<first)return false;
            b=a+d*last;a+=d*first;return true;
        }

        static Color RouteInk(Access access)=>access switch
        {
            Access.Open=>new("e1ca8cb8"),
            Access.Temporary=>new("9ed2dcbf"),
            Access.Closed=>new("d18a7ac9"),
            _=>new("a4a7ae8f")
        };
        static Vector2 RouteMidpoint(Vector2[] points)
        {
            float total=0;
            for(int i=1;i<points.Length;i++)total+=points[i-1].DistanceTo(points[i]);
            float left=total*.5f;
            for(int i=1;i<points.Length;i++)
            {
                float length=points[i-1].DistanceTo(points[i]);
                if(left<=length&&length>.0001f)return points[i-1].Lerp(points[i],left/length);
                left-=length;
            }
            return points[^1];
        }
        void PaintRoutes(CanvasItem c)
        {
            foreach(var route in owner.routes)
            {
                Color ink=RouteInk(route.State);
                float width=compact?1.5f:2.6f;
                if(PlayerPreferences.Current.Contrast){width+=1;ink.A=1;}
                bool dotted=route.State!=Access.Open;
                int phase=0;
                for(int i=1;i<route.Points.Length;i++)
                {
                    var p0=route.Points[i-1];var p1=route.Points[i];
                    // Sample the real route in world space before projection;
                    // a long segment may cross a projection triangle.
                    float delta=(p1/owner.extent-p0/owner.extent).Length();
                    int steps=Math.Clamp(Mathf.CeilToInt(delta*Columns*4),1,256);
                    for(int j=0;j<steps;j++,phase++)
                    {
                        var auv=owner.Project(p0.Lerp(p1,j/(float)steps));
                        var buv=owner.Project(p0.Lerp(p1,(j+1)/(float)steps));
                        if(!owner.VisibleUv(auv)||!owner.VisibleUv(buv))continue;
                        // Dashes coded by state as well as color.
                        if(dotted&&!DashVisible(route.State,phase))continue;
                        var a=ToScreen(auv);var b=ToScreen(buv);
                        if(!SegmentClip(ref a,ref b))continue;
                        c.DrawLine(a,b,new Color(.055f,.062f,.08f,.68f),width+1.5f,true);
                        c.DrawLine(a,b,ink,width,true);
                    }
                }
                if(route.State==Access.Closed)
                {
                    var uv=owner.Project(RouteMidpoint(route.Points));
                    var at=ToScreen(uv);
                    if(owner.VisibleUv(uv)&&InViewport(at,8))
                    {
                        float r=compact?3:6;
                        c.DrawCircle(at,r+3,new("141923"));
                        c.DrawLine(at+new Vector2(-r,-r),at+new Vector2(r,r),ink,2,true);
                        c.DrawLine(at+new Vector2(-r,r),at+new Vector2(r,-r),ink,2,true);
                    }
                }
            }
        }
        void PaintAtlasNames(CanvasItem c)
        {
            var font=NoOoluthAtlasNames.Calligraphy;
            var used=new List<Rect2>();
            var labels=owner.NamesForAtlas().ToList();
            // The chosen objective's discovered locality may be named even in
            // the regional view. It is the only supplementary label there.
            if(owner.nameMode!=2&&owner.questEvents.FirstOrDefault(m=>m.Id==owner.activeQuest&&owner.EventVisible(m)) is {} active&&
                owner.KnownPlace(active.World) is {} place)
            {
                if(owner.nameMode==1)labels.RemoveAll(x=>x.Text==place);
                labels.Add(new("selected-local",place,owner.Project(active.World),0,false));
            }
            foreach(var label in labels.OrderByDescending(x=>x.Major).ThenByDescending(x=>x.Id=="selected-local"))
            {
                int fs=label.Major?(label.Id=="city"?29:32):22;
                if(PlayerPreferences.Current.Contrast)fs+=2;
                float width=font.GetStringSize(label.Text,HorizontalAlignment.Left,-1,fs).X;
                float height=font.GetHeight(fs);
                var p=ToScreen(label.Uv);
                // A few restrained offsets prevent overlapping inscriptions.
                // Keep the label anchored to the observed locality; never wrap
                // unknown territory in an artificial caption plate.
                Vector2[] offsets=label.Major?[Vector2.Zero,new(0,-23),new(0,23)]:
                    label.Id=="selected-local"?[new(0,-30),new(0,30),new(30,-24),new(-30,-24)]:
                    [new(0,-12),new(0,16),new(0,-32)];
                foreach(var offset in offsets)
                {
                    var center=p+offset;var bounds=new Rect2(center-new Vector2(width*.5f+6,height*.55f+4),new(width+12,height+8));
                    if(!new Rect2(5,5,Size.X-10,Size.Y-10).Encloses(bounds)||used.Any(r=>r.Intersects(bounds)))continue;
                    used.Add(bounds);
                    c.DrawSetTransform(center,label.Angle,Vector2.One);
                    var baseline=new Vector2(-width*.5f,font.GetAscent(fs)-height*.5f);
                    var color=label.Major?new Color("f5e1b4"):new Color("eadbc0");
                    c.DrawStringOutline(font,baseline,label.Text,HorizontalAlignment.Left,-1,fs,PlayerPreferences.Current.Contrast?4:3,new Color("1b1b20dc"));
                    c.DrawString(font,baseline,label.Text,HorizontalAlignment.Left,-1,fs,color);
                    c.DrawSetTransform(Vector2.Zero);
                    break;
                }
            }
        }
        void PaintSymbols(CanvasItem c)
        {
            PaintRoutes(c);
            if(!compact&&owner.ShoreLayer)
            {
                // Short dashes stay within surveyed cells, even across a gap in the fog.
                foreach(var (a,b) in NoOoluth.SurveyedShore(owner))
                {
                    var p=ToScreen(owner.Project(a));var q=ToScreen(owner.Project(b));
                    if(!InViewport(p,3)||!InViewport(q,3))continue;
                    c.DrawLine(p,q,new Color("442e25"),4,true);
                    c.DrawLine(p,q,new Color("f6d697"),2,true);
                }
            }
            if(!compact)PaintAtlasNames(c);
            if(!compact&&owner.questRoute.Length>1&&!owner.TutorialActive)
            {
                for(int i=1;i<owner.questRoute.Length;i++)
                {
                    var p0=owner.questRoute[i-1];var p1=owner.questRoute[i];
                    int count=Math.Clamp(Mathf.CeilToInt(p0.DistanceTo(p1)/60),1,256);
                    for(int j=0;j<count;j++)
                    {
                        var auv=owner.Project(p0.Lerp(p1,j/(float)count));
                        var buv=owner.Project(p0.Lerp(p1,(j+.65f)/count));
                        if(!owner.VisibleUv(auv)||!owner.VisibleUv(buv))continue;
                        var a=ToScreen(auv);var b=ToScreen(buv);
                        if(!SegmentClip(ref a,ref b))continue;
                        c.DrawLine(a,b,new Color("28202a"),6,true);c.DrawLine(a,b,new Color("ffdb88"),3,true);
                    }
                }
            }
            foreach(var marker in owner.DisplayEvents(compact))
            {
                if(!owner.EventVisible(marker))continue;
                var point=ToScreen(owner.Project(marker.World));float size=MarkerSize(marker);
                if(!InViewport(point,size+2))continue;
                if(marker.QuestGlyph!=null)
                {
                    bool active=marker.Id==owner.activeQuest;
                    var ink=marker.State==Access.Closed?new Color("d7bdeb"):active||marker.QuestGlyph is "!" or "?"?new Color("ffe6a3"):Text;
                    if(active&&marker.QuestGlyph=="◆")
                    {
                        float r=size+3;
                        Vector2[] diamond=[point+new Vector2(0,-r),point+new Vector2(r,0),point+new Vector2(0,r),point+new Vector2(-r,0)];
                        c.DrawColoredPolygon(diamond,Dark);c.DrawPolyline([..diamond,diamond[0]],ink,2,true);
                        c.DrawCircle(point,compact?2:3,ink);
                    }
                    else
                    {
                        c.DrawCircle(point,size+2,Dark);
                        c.DrawArc(point,size+2,0,Mathf.Tau,24,ink,2,true);
                        int glyphSize=marker.QuestGlyph is "!" or "?"?(compact?16:24):(compact?13:19);
                        float baseline=(ThemeDB.FallbackFont.GetAscent(glyphSize)-ThemeDB.FallbackFont.GetDescent(glyphSize))*.5f;
                        c.DrawString(ThemeDB.FallbackFont,point+new Vector2(-size-2,baseline),marker.QuestGlyph,HorizontalAlignment.Center,2*(size+2),glyphSize,ink);
                    }
                }
                else if(owner.PinnedMarker==marker.Id)
                    DrawPin(c,point,size,marker.State==Access.Closed?RouteInk(marker.State):new Color("ffdb88"));
                else
                {
                    Vector2[] diamond=[point+new Vector2(0,-size),point+new Vector2(size,0),
                        point+new Vector2(0,size),point+new Vector2(-size,0)];
                    c.DrawColoredPolygon(diamond,Dark);
                    Color markerInk=marker.State==Access.Open?Gold:RouteInk(marker.State);
                    c.DrawPolyline([..diamond,diamond[0]],markerInk,1.4f,true);
                    if(marker.State==Access.Closed)
                    {
                        float r=compact?2.2f:3.3f;
                        c.DrawLine(point+new Vector2(-r,-r),point+new Vector2(r,r),markerInk,1.4f,true);
                        c.DrawLine(point+new Vector2(-r,r),point+new Vector2(r,-r),markerInk,1.4f,true);
                    }
                    else c.DrawCircle(point,compact?1.5f:2.2f,Text);
                }
                if(!compact&&owner.SelectedMarker==marker.Id)c.DrawArc(point,size+6,0,Mathf.Tau,32,Gold,1.4f,true);
            }
            if(owner.hasLocation)
            {
                var at=ToScreen(owner.playerUv);float r=compact?4:6;
                c.DrawCircle(at,r+4,Dark,true);
                c.DrawArc(at,r+4,0,Mathf.Tau,32,Gold,1.6f,true);
                c.DrawCircle(at,r,new("ffe6a3"),true);
            }
            if(compact)
            {
                var center=Size*.5f;float r=Size.X*.5f-2;
                c.DrawArc(center,r,0,Mathf.Tau,96,new Color("d0b782"),1.9f,true);
                c.DrawArc(center,r-3,0,Mathf.Tau,96,new Color("625e50bd"),1f,true);
                for(int i=0;i<4;i++)
                {
                    var p=Vector2.Up.Rotated(i*Mathf.Pi/2);
                    c.DrawLine(center+p*(r-8),center+p*(r+1),Gold,1.4f,true);
                }
                c.DrawString(Veilles.Title,new Vector2(center.X-12,19),"N",HorizontalAlignment.Center,24,20,Text);
                c.DrawString(ThemeDB.FallbackFont,new Vector2(center.X-38,Size.Y-17),"M  ·  Carte",HorizontalAlignment.Center,76,11,Text);
            }
            else
            {
                c.DrawRect(new Rect2(Vector2.Zero,Size),new Color(Gold,.68f),false,1.5f,true);
                c.DrawRect(new Rect2(Vector2.One*4,Size-Vector2.One*8),new Color(Gold,.2f),false,1,true);
                var north=new Vector2(Size.X-37,34);
                c.DrawLine(north+new Vector2(0,-15),north+new Vector2(0,18),Gold,1.4f,true);
                c.DrawColoredPolygon([north+new Vector2(0,-17),north+new Vector2(-5,-6),north+new Vector2(5,-6)],Gold);
                c.DrawString(Veilles.Title,north+new Vector2(-5,37),"N",HorizontalAlignment.Left,-1,18,Text);
            }
        }
        sealed partial class Overlay(MapSurface map):Control
        {
            public override void _Draw()=>map.PaintSymbols(this);
        }
    }

    // A brass pin replaces the ordinary diamond at the same coordinate.
    internal static void DrawPin(CanvasItem c,Vector2 point,float radius,Color ink)
    {
        var head=point-Vector2.Down*(radius*.65f);
        c.DrawLine(head,point+Vector2.Down*radius,Dark,radius*.55f,true);
        c.DrawLine(head,point+Vector2.Down*radius,ink,2,true);
        c.DrawCircle(head,radius*.86f,Dark);
        c.DrawArc(head,radius*.67f,0,Mathf.Tau,28,ink,2,true);
        c.DrawCircle(head,radius*.28f,ink);
    }
    sealed partial class Legend(NoOoluthCartography owner) : Control
    {
        public override void _Draw()
        {
            var center=Size.X/2;
            DrawLine(new Vector2(center-580,2),new Vector2(center+580,2),new Color(Gold,.46f),1,true);
            var entries=new (string,Color,bool)[]{
                ("Position",new("ffe6a3"),false),("Passage connu",new("e1ca8c"),false),
                ("Temporaire",new("9ed2dc"),true),("Fermé",new("d18a7a"),true),
                ("État inconnu",new("a4a7ae"),true),("Événement",Gold,false),("Piste suivie",new("ffdb88"),false)
            };
            for(int i=0;i<entries.Length;i++)
            {
                if(i==6&&owner.PinnedMarker==null)continue;
                var x=center-625+i*(owner.PinnedMarker==null?213:183);
                var (label,color,dashed)=entries[i];
                if(i==0){DrawCircle(new(x+14,21),5,color);DrawArc(new(x+14,21),8,0,Mathf.Tau,32,Gold,1,true);}
                else if(i==5)
                {
                    Vector2 at=new(x+14,21);
                    Vector2[] diamond=[at+new Vector2(0,-8),at+new Vector2(8,0),at+new Vector2(0,8),at+new Vector2(-8,0)];
                    DrawColoredPolygon(diamond,Dark);DrawPolyline([..diamond,diamond[0]],color,1.3f,true);
                }
                else if(i==6)DrawPin(this,new(x+14,23),9,color);
                else if(!dashed)DrawLine(new(x,21),new(x+30,21),color,3,true);
                else for(int j=0;j<12;j++)
                    if(DashVisible(i==2?Access.Temporary:i==3?Access.Closed:Access.Unknown,j))
                        DrawLine(new(x+j*2.5f,21),new(x+(j+1)*2.5f,21),color,3,true);
                DrawString(ThemeDB.FallbackFont,new(x+39,27),label,HorizontalAlignment.Left,-1,17,Text);
            }
            DrawString(ThemeDB.FallbackFont,new(center-340,56),owner.TutorialActive?"Les lieux se révèlent au fil de votre exploration":$"Survol ou Tab · Examiner un repère     /     {GameControls.Label(GameControls.Map)} ou Échap · Fermer",
                HorizontalAlignment.Center,680,16,Muted);
        }
    }
}
