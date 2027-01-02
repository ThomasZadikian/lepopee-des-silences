using Godot;
using System.Text.Json;

public partial class Camp : Node2D
{
    readonly ExplorationCamera explorationCamera=new();
    sealed class Art { public required Sprite2D Sprite; public required long Key; public required int Sequence; public long LayerOrder; }
    sealed record Piece(Art Art, Vector2 At, Vector2 Size, float Pivot, float Drift, float Relief, bool Flip, ShaderMaterial? Reveal, float Foot, Sprite2D? Glow);
    sealed record Actor(string Id, string Site, Art Art, Vector2 Fixed, int Row, bool Flip, bool Hero, float Size, float Pivot = 114f / 128);
    sealed record Site(string Id,string Name,Vector2 At,Vector2 Stand);
    sealed record Page(string Name,string Text,string? Portrait);
    readonly List<Art> all=[];
    readonly List<Piece> pieces=[];
    readonly List<Actor> actors=[];
    readonly Dictionary<string,Site> sites=[];
    readonly Queue<Vector2> route=new();
    readonly List<Page> pages=[];
    readonly Font font=ThemeDB.FallbackFont;
    JsonElement data;
    CampGrid grid=null!;
    ScenePropGeometry propGeometry=null!;
    Node2D world=null!;
    Sprite2D forest=null!, haze=null!;
    Actor player=null!;
    MapAtmosphere campAir=null!;
    AmbientLife campLife=null!;
    readonly List<Art> faunaDepth=[];
    int livingPlants;
    PicturalCharacterLight characterLight=null!;
    ExplorationArtPalette quickCampArts=null!;
    Art quickCampCaster=null!;
    // Keep the approved character scale. Ground contacts follow reusable prop
    // geometry rather than a prepainted obstacle mask.
    const float RoomScale=1.5f, FollowZoom=1.812744f, WalkSpeed=125f/RoomScale;
    MapAtmosphere.Body[] feet=[];
    float tour;
    readonly bool demo=OS.GetCmdlineUserArgs().Contains("--clearing-intro-autoplay");
    Site? pending,preferredContact;
    Vector2 pos, extent;
    Vector2 appearance;
    float zoom=1, zoomFrom=1, zoomSince=-1, elapsed, stride, pageTime, noticeTime;
    int phase, row, page, lastDepth=-1;
    bool follow, flip, wasSouth,traveling;
    string notice="", dialog="", smokeCapture="";
    bool noticeImmediate;
    sealed record CampSave(int Version,float X,float Y,int Phase,bool Follow,string? GivenName=null);
    CampHud hud=null!;
    ExplorerNotebook notebook=null!;
    Button notebookButton=null!, artsButton=null!, menuButton=null!;
    NativeConversationOverlay campPause=null!;
    static readonly Vector2 WestEntryFromClearing=NativePrologueTravel.CampWest;
    readonly string[] phases=["explore","hizumi","siblings","report","ruins"];

    static string Str(JsonElement e,string k)=>e.GetProperty(k).GetString()!;
    static float F(JsonElement e,string k,float fallback=0)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetSingle():fallback;
    static bool B(JsonElement e,string k)=>e.TryGetProperty(k,out var v)&&v.ValueKind==JsonValueKind.True;
    static Vector2 P(JsonElement e)=>new(F(e,"x"),F(e,"y"));
    static Vector2 Pair(JsonElement e)=>new(e[0].GetSingle(),e[1].GetSingle());
    static int Order(float y)=>(int)Math.Floor(y*10+.5)+1;
    static Texture2D Tex(string p)=>GD.Load<Texture2D>(p)??throw new InvalidOperationException(p);
    static JsonElement Json(string p)=>JsonDocument.Parse(Godot.FileAccess.GetFileAsString(p)).RootElement.Clone();

    public override void _Ready(){
        try{
            ExplorationSoundscape.Attach(this,"camp",()=>pos);
            data=Json("res://assets/camp.json");
            extent=new(F(data,"width"),F(data,"height"));
            pos=P(data.GetProperty("entrance"));
            propGeometry=ScenePropGeometry.Read(data);
            grid=propGeometry.Grid(data);
            bool arrivedFromClearing=NativeProfile.ArrivingFromClearing;
            NativeProfile.ArrivingFromClearing=false;
            if(arrivedFromClearing)
            {
                pos=WestEntryFromClearing;wasSouth=true;row=3;arrivalStage=ArrivalPending;
                if(!grid.Can(pos))throw new InvalidOperationException("Entrée ouest du Camp impraticable.");
            }
            world=new Node2D();AddChild(world);
            characterLight=new(Tex(Str(data,"floor")));
            forest=Sprite(Str(data,"forest"),new(-.095f*extent.X,-.12f*extent.Y),extent*new Vector2(1.19f,1.26f),-3000);
            Sprite(Str(data,"floor"),Vector2.Zero,extent,-2999).Material=new ShaderMaterial{Shader=GD.Load<Shader>("res://FloorFade.gdshader")};
            var shadowTexture=Radial(new Color(.07f,.035f,.09f,.64f),64);
            var additive=new CanvasItemMaterial{BlendMode=CanvasItemMaterial.BlendModeEnum.Add};
            var glowTexture=Radial(new Color(1f,.60f,.18f,.37f),128);
            var fade=GD.Load<Shader>("res://CanvasReveal.gdshader");
            foreach(var p in data.GetProperty("pieces").EnumerateArray()){
                var placement=propGeometry.Placements[Str(p,"id")];
                var at=placement.At;var size=placement.Size;
                var art=Register(Sprite(Str(p,"texture"),at,size),placement.Depth);
                art.LayerOrder=p.GetProperty("key").GetInt64();
                if(F(p,"shadow")>0&&placement.Collision is {} contact)
                {
                    var bounds=contact.Bounds;
                    var shadowSize=new Vector2(bounds.Size.X*1.14f,Math.Max(12,bounds.Size.Y*.70f));
                    var center=new Vector2(bounds.GetCenter().X,placement.Foot-shadowSize.Y*.30f);
                    if(placement.Depth<0)center=bounds.GetCenter();
                    var shadow=ImageSprite(shadowTexture,center-shadowSize*.5f,shadowSize,-2998);
                    shadow.Modulate=new Color(1,1,1,Mathf.Clamp(F(p,"shadow"),0,1));
                }
                var fl=B(p,"flip");ShaderMaterial? mask=null;
                if(B(p,"fabric")){mask=new(){Shader=fade};mask.SetShaderParameter("size_px",size);art.Sprite.Material=mask;}
                Sprite2D? glow=null;
                if(p.TryGetProperty("lamp",out var a)||B(p,"fire")){
                    bool fire=B(p,"fire");var rel=fire?new Vector2(.5f,.46f):Pair(a);
                    var center=at-new Vector2(size.X/2,size.Y)+size*rel;
                    var d=fire?size.X*1.54f:Math.Min(size.X*1.8f,size.Y*.42f);
                    glow=ImageSprite(glowTexture,center-new Vector2(d/2,d/2),new(d,d));
                    glow.Material=additive;
                    Register(glow,art.Key+(fire?(long)Math.Round(size.Y*6):0)).LayerOrder=art.LayerOrder;
                }
                pieces.Add(new(art,at,size,F(p,"pivot"),F(p,"drift"),F(p,"relief"),fl,mask,placement.Foot,glow));
            }
            haze=ImageSprite(Radial(new Color(.54f,.56f,.71f,.12f),128),new(245,192),new(1020,350));
            haze.Material=additive;haze.ZIndex=-2997;
            CreatePickups();
            foreach(var e in data.GetProperty("sites").EnumerateArray()){
                var s=new Site(Str(e,"id"),Str(e,"name"),P(e),Pair(e.GetProperty("approach")));sites.Add(s.Id,s);
            }
            var restStand=grid.Recover(new Vector2(345,735),P(data.GetProperty("entrance")),160);
            sites.Add("camp-rest",new Site("camp-rest","Se reposer",new Vector2(345,660),restStand));
            var westExit=new Site("clearing-return","Clairière",new(194,880),WestEntryFromClearing);
            if(!grid.Can(westExit.Stand))throw new InvalidOperationException("Sortie ouest impraticable.");
            sites.Add(westExit.Id,westExit);
            MountCampPassages();
            foreach(var e in data.GetProperty("residents").EnumerateArray()){
                var id=Str(e,"id");var p=P(e);var dim=id switch{"basile"=>.08f,"nora"=>.075f,"iria"=>.064f,"silas"=>.061f,_=>.071f};
                bool mobile=CampMobileCharsets.IsMobile(id);
                var sheet=Tex(mobile?CampMobileCharsets.Path(id):Str(e,"texture"));
                var region=new Rect2((mobile?0:CampMobileCharsets.StaticFrame(id,false))*ExplorationCharsets.Cell,0,ExplorationCharsets.Cell,ExplorationCharsets.Cell);
                var sprite=ImageSprite(new AtlasTexture{Atlas=sheet,Region=region,FilterClip=true},p,Vector2.One);
                ExplorationCharsets.Configure(sprite);
                actors.Add(new(id,id,Register(sprite,Order(p.Y)),p,0,false,false,extent.X*dim,1));
            }
            foreach(var e in data.GetProperty("companions").EnumerateArray()) {
                var id=Str(e,"id");actors.Add(Hero(id,Str(e.GetProperty("site"),"id"),P(e),id=="mane"?0:1,id=="thomas"));
            }
            player=Hero("porteur","",pos,0,false);
            ExplorationCharsets.Configure(player.Art.Sprite);
            // Only independent flowers and fronds are flexible; never tents,
            // rocks, pickup sprites, the floor, or a registered solid root.
            livingPlants=AmbientFoliage.Attach(pieces.Where(p=>p.Reveal==null&&
                (p.Art.Sprite.Texture.ResourcePath.Contains("/fern.webp")||p.Art.Sprite.Texture.ResourcePath.Contains("/flowers.webp")))
                .Where((_,i)=>i%2==0).Select(p=>p.Art.Sprite),reducedTutorialMotion,maximum:16);
            campLife=new(world,AmbientLife.Room.Camp,extent,reducedTutorialMotion,p=>grid.Can(p),characterLight);
            foreach(var animal in campLife.Animals)faunaDepth.Add(Register(animal.Sprite,Order(animal.Ground.Y)));
            feet=new MapAtmosphere.Body[actors.Count+1];
            campAir=new MapAtmosphere(world,
                [new(new(1130,458),new(590,86),-.4f,new Color(1,.66f,.32f,.15f)),
                 new(new(730,617),new(380,90),-.28f,new Color(1,.65f,.29f,.10f))],
                [new(new(1350,235),new(620,72),-.62f,new Color(1,.74f,.38f,.12f)),
                 new(new(1425,230),new(540,33),-.63f,new Color(1,.78f,.42f,.085f))],
                32,-2100,-1700,1200,reducedTutorialMotion);
            BuildVeilOverlay();
            var ui=new CanvasLayer{Layer=2};AddChild(ui);hud=new CampHud(this);ui.AddChild(hud);
            notebookButton=NativeUi.ExplorationButton("Carnet",NativeUi.NotebookSlot);
            notebookButton.TooltipText=$"Ouvrir le Carnet des explorateurs ({GameControls.Label(GameControls.Book)})";
            ui.AddChild(notebookButton);
            notebook=new ExplorerNotebook(notebookButton,()=>ExplorerNotebook.Party(NativeProfile.DisplayName,phase),()=>Save(showNotice:false),
                ()=>veil.Unlocked,ToggleVeil,()=>veil.Active);
            ui.AddChild(notebook);
        notebook.BindExplorationXp(()=>pos,p=>world.GetGlobalTransformWithCanvas()*p);
        notebook.BindQuests(()=>QuestRegistry.Prologue(ObjectiveText,NativeProfile.Inventory,"Camp des fouilles",phase),()=>!traveling&&!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!campPause.Visible&&!quickCampArts.BlocksMovement,
            tutorialPulse:()=>ObjectiveHighlight||NotificationHighlight?TutorialPulse:null,
            tutorialNotice:()=>NotificationHighlight?QuestNotification:null);
            artsButton=NativeUi.ExplorationButton("Arts",NativeUi.ArtsSlot,()=>quickCampArts.TogglePalette());
            artsButton.Disabled=!veil.Unlocked;
            artsButton.TooltipText=veil.Unlocked?$"Palette rapide des Arts ({GameControls.Label(GameControls.Arts)})":NativeProfile.ArtsLockedReason;
            ui.AddChild(artsButton);
            menuButton=NativeUi.ExplorationButton("Menu",NativeUi.MenuSlot,OpenPause);
            menuButton.TooltipText="Ouvrir le menu du prologue (Échap)";
            ui.AddChild(menuButton);
            campPause=new NativeConversationOverlay(GetViewportRect().Size);ui.AddChild(campPause);campPause.Hide();
            campPause.AddChoice("Sauvegarder",OpenManualSave);
            campPause.AddChoice("Retour au titre",()=>ReturnCampToTitle());
            campPause.AddChoice("Reprendre",Dismiss);
            notebookButton.VisibilityChanged+=()=>{artsButton.Visible=notebookButton.Visible;menuButton.Visible=notebookButton.Visible;};
            quickCampArts=new ExplorationArtPalette(this,world,ui,()=>!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen,
                ()=>ExplorerNotebook.Party(NativeProfile.DisplayName,phase),veil,()=>Save(showNotice:false),()=>{route.Clear();pending=null;},p=>grid.Can(p),-2101,1,reducedTutorialMotion);
            quickCampCaster=Register(quickCampArts.Caster,Order(pos.Y));
            NativeUi.VerifyExplorationNavigation(notebookButton,artsButton,menuButton);
            var resume=NativeProfile.Resume;
            NativeProfile.Resume=null;
            if(resume is {Scene:"camp"}) Restore(resume.X,resume.Y,resume.Phase,resume.Follow,resume.Name,resume.CampArrival,resume.Bag);
            if(arrivedFromClearing)PresentArrival(ui);
            if(NativeProfile.NewPrologue){NativeProfile.NewPrologue=false;Save(showNotice:false);}
            ExplorationEnduranceGauge.Attach(this,()=>player.Art.Sprite,()=>NativeProfile.Inventory,()=>!traveling&&!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen&&!campPause.Visible&&!quickCampArts.BlocksMovement);
            WorldTimePresentation.Attach(this,world,WorldTimePresentation.Exposure.Outdoor,()=>pos,
                ()=>!traveling&&!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen&&!campPause.Visible&&!quickCampArts.BlocksMovement,
                ()=>Save(showNotice:false),
                ()=>pieces.Where(p=>p.Glow!=null&&p.Glow.Visible).Select(p=>new WorldTimePresentation.Lamp(
                    p.Glow!.Position+p.Glow.Texture.GetSize()*p.Glow.Scale*.5f,new(205,145))).Take(8).ToArray(),
                campAir.SetNaturalLight,radarGrid:()=>grid);
            Layout();
            var args=OS.GetCmdlineUserArgs();
            if(ExplorationMapAudit.Start(this,world,grid,extent,pos,"camp",sites.Values.Select(s=>Stand(s)).Concat([new Vector2(1345,507),new(1308,782),new(1460,500),new(1550,550)]).ToArray()))return;
            if(resume is {Scene:"camp"}&&!arrivedFromClearing)
                NativePrologueTravel.Arrive(this,"camp",arrivalInputLocked,CampLeg(pos==NativePrologueTravel.CampTemple?sites["ruin"].At:westExit.At,pos));
            if(arrivedFromClearing)
            {
                VerifyClearingArrival();
                if(args.Contains("--clearing-intro-smoke"))
                {
                    CallDeferred(nameof(ReturnToTitleAfterClearingSmoke));return;
                }
            }
            if(args.Contains("--desktop-flow-smoke")&&NativePrologueTravel.Stage(GetTree()) is "camp-after-temple" or "camp-after-clearing")
            {CallDeferred(nameof(VerifyReturnCamp));return;}
            if(args.Contains("--prologue-smoke") || args.Contains("--desktop-flow-smoke")){
                if(args.Contains("--desktop-flow-smoke")&&!GetTree().Root.HasMeta("clearing_arrival_verified"))
                    throw new InvalidOperationException("La nouvelle traversée doit atteindre le camp depuis la clairière.");
                if(args.Contains("--desktop-flow-smoke") && NativeProfile.DisplayName!="Alix")
                    throw new InvalidOperationException("Le titre ne transmet pas le nom au Camp.");
                Smoke();
                CallDeferred(nameof(EnterTempleFromFinalDialogue));
                return;
            }
            if(args.Contains("--smoke")||args.Contains("--camp-smoke")){Smoke();GetTree().Quit();}
            if(args.FirstOrDefault(a=>a.StartsWith("--camp-conversation-preview=",StringComparison.Ordinal)) is string scenePreview){
                PreviewCompanionConversation(scenePreview.Split('=',2)[1]);return;
            }
            if(args.Contains("--capture")){
                int i=Array.IndexOf(args,"--capture");
                smokeCapture=i+1<args.Length?args[i+1]:"user://camp.png";
                if(args.Contains("--follow")){follow=true;zoom=FollowZoom;Layout();}
                CallDeferred(nameof(Capture));
            }
        }catch(Exception e){GD.PushError(e.ToString());GetTree().Quit(1);}
    }

    void VerifyClearingArrival()
    {
        if(pos!=WestEntryFromClearing||phase!=0||!grid.Can(pos)||!wasSouth||
            pos.DistanceTo(sites["anselme"].At)>100||grid.Path(pos,sites["basile"].Stand).Length==0)
            throw new InvalidOperationException("Arrivée du Porteur au mauvais endroit ou progression du camp altérée.");
        if(NativePrologueSave.IsVerification)
        {
            VerifyArrivalTutorial();
            PrologueVisualChecks.VerifyLive(this,"camp",player.Art.Sprite);
            GetTree().Root.SetMeta("clearing_arrival_verified",true);
            GD.Print("CAMP_WEST_ARRIVAL_OK : entrée ouest gardée par Anselme, recrutement et chemin vers Basile intacts.");
        }
    }
    void VerifyReturnCamp()
    {
        try
        {
            NativePrologueTravel.VerifyBag(GetTree());
            bool fromTemple=NativePrologueTravel.Stage(GetTree())=="camp-after-temple";
            if(phase!=4||arrivalStage!=ArrivalCompleted||arrivalInputLocked||dialog!=""||follow||zoom!=1||
                pos!=(fromTemple?NativePrologueTravel.CampTemple:NativePrologueTravel.CampWest))
                throw new Exception("Retour au Camp : position, caméra ou progression altérée.");
            if(!veil.Unlocked||veil.Active||!NativeProfile.ArtsIntroduced)
                throw new Exception("Le retour doit conserver les Arts appris, mais pas leur activation locale.");
            int satyrBefore=NativeProfile.Inventory.ManaFor("thomas");
            quickCampArts.VerifyKeyboardPalette("thomas");Layout();
            if(!quickCampArts.Projected||!quickCampArts.Caster.Visible||NativeProfile.Inventory.ManaFor("thomas")!=satyrBefore)
                throw new Exception("Le menu rapide doit être réutilisable dans le Camp.");
            quickCampArts.CancelContext();Layout();
            int manaBefore=NativeProfile.Inventory.Mana;
            veil.Advance(10);notebook.VerifyVeilCommand();Layout();
            if(NativeProfile.Inventory.Mana!=manaBefore)throw new Exception("Le Voile ne doit consommer aucun PM au retour dans le Camp.");
            if(!veil.Active||pickups.Values.Any(p=>p.Sprite.Visible))throw new Exception("Le Voile doit être réutilisable sans recréer les trouvailles.");
            notebook.VerifyVeilCommand();Layout();
            if(fromTemple)
            {
                if(!NativeProfile.Inventory.HasAlexPencil)throw new Exception("Le crayon caché doit revenir au Camp.");
                VerifyAlexPencilReturn();
            }
            NativePrologueTravel.UpdateProofBag(GetTree());
            var target=sites[fromTemple?"clearing-return":"ruin"];
            if(fromTemple)NativePrologueTravel.VerifyCheckpoint(NativePrologueTravel.Destination("clearing",NativePrologueTravel.ClearingEast,phase,ArrivalCompleted));
            NativePrologueTravel.SetStage(GetTree(),fromTemple?"clearing-after-camp":"temple-after-camp");
            Go(target.Stand,null);
            for(int i=0;i<1200&&!traveling;i++)_Process(.05);
            if(!traveling||dialog!="")throw new Exception("Le passage de retour doit être automatique sur la carte.");
        }
        catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(1);}
    }
    void ReturnToTitleAfterClearingSmoke()=>GetTree().ChangeSceneToFile(NativeProfile.MenuScene);

    async void Capture(){
        // Let the shared radar and quest controls complete their first layout.
        for(int i=0;i<12;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        var img=GetViewport().GetTexture().GetImage();
        var error=img.SavePng(smokeCapture);GD.Print($"capture: {error}");GetTree().Quit(error==Error.Ok?0:1);
    }
    void Smoke(){
        CampDomainProof.Run();
        var originalBag=NativeProfile.Inventory;
        try
        {
            NativeProfile.Inventory=NativePrologueInventory.Restore(originalBag.Export());
            var gauge=GetNode<ExplorationEnduranceGauge>("EnduranceHUD/JaugeEndurance");
            var sprint=NativeProfile.Inventory.PlanSprint(1,100,true,true);
            NativeProfile.Inventory.CompleteSprint(sprint,sprint.Budget);gauge._Process(0);
            var sprite=player.Art.Sprite;var head=sprite.GetGlobalTransformWithCanvas()*new Vector2(sprite.Texture.GetWidth()*.5f,0);
            if(!gauge.Visible||gauge.Size!=new Vector2(48,6)||Math.Abs(gauge.Position.X+gauge.Size.X/2-head.X)>.01f||gauge.Position.Y+gauge.Size.Y>=head.Y)
                throw new Exception("Jauge d’endurance : ancrage au-dessus du Porteur incorrect.");
            var recovery=NativeProfile.Inventory.PlanSprint(1,0,false,false);
            NativeProfile.Inventory.CompleteSprint(recovery,0);gauge._Process(0);
            if(gauge.Visible)throw new Exception("Jauge d’endurance encore visible à pleine capacité.");
            GD.Print("EXPLORATION_ENDURANCE_GAUGE_OK");
        }
        finally{NativeProfile.Inventory=originalBag;}
        VerifyCampPassageMarkers();
        hud.VerifyMarkers();VerifyCampSharedNotices();
        campLife.Verify(AmbientLife.Room.Camp);
        if(reducedTutorialMotion?livingPlants!=0:livingPlants==0||livingPlants>16)
            throw new InvalidOperationException("Végétation indépendante du Camp : budget ou mouvement réduit.");
        GD.Print("AMBIENT_FOLIAGE_OK Camp : "+livingPlants+" cutouts souples, aucun décor solide.");
        menuButton.EmitSignal(Button.SignalName.Pressed);
        if(dialog!="pause")throw new InvalidOperationException("Le bouton Menu du Camp doit ouvrir la pause.");
        Dismiss();if(dialog!="")throw new InvalidOperationException("La pause du Camp doit pouvoir être refermée.");
        ExplorationCharsets.Verify();
        VerifyResidents();
        VerifyNpcProximity();
        VerifyResidentDialogues();
        VerifyPersonSeparation();
        var silas=actors.Single(a=>a.Id=="silas").Art.Sprite;
        var atlas=(AtlasTexture)silas.Texture;
        float startTime=silasClock;
        silasClock=1.1f;Layout();
        var firstCell=atlas.Region;
        var firstFoot=Stand(sites["silas"]);
        silasClock=1.5f;Layout();
        if(atlas.Region==firstCell||silas.FlipH||firstFoot==Stand(sites["silas"]))
            throw new Exception("Marche de Silas figée.");
        silasClock=9.5f;Layout();
        if(!silas.FlipH)throw new Exception("Silas ne se retourne pas.");
        silasClock=startTime;Layout();
        GD.Print("CAMP_MOTION_OK");
        notebook.Verify(1, () => {
            var before=follow;
            _Input(new InputEventKey { Keycode=Key.V, Pressed=true });
            if(follow!=before)throw new InvalidOperationException("Le Carnet doit bloquer les commandes de carte.");
        },artsButton);
        _Input(new InputEventKey{Keycode=Key.V,Pressed=true});
        if(follow||zoom!=1)throw new Exception("Le Camp ne doit plus accepter le zoom manuel.");
        var text=Str(data,"briefing");
        var pages=NativeUi.Paginate(text).ToArray();
        if(pages.Length<2||pages.Any(p=>p.Split('\n').Length>3)||
            string.Join(" ",pages).Replace('\n',' ')!=text)
            throw new Exception("Pagination de Basile");
        if(NativeProfile.Dialogue("[[PLAYER]]").Contains("[["))throw new Exception("Nom du Porteur");
        if(pieces.Count!=205||data.GetProperty("layers").GetArrayLength()!=16)throw new Exception("Inventaire du décor inattendu.");
        if(!grid.Can(pos))throw new Exception("Point de départ non praticable.");
        foreach(var id in new[]{"basile","hizumi","siblings","ruin"})
            if(grid.Path(pos,sites[id].Stand).Length==0) throw new Exception("Chemin absent : "+id);
        // The real painted foot contacts of the east roof posts must be
        // solid; the dirt immediately behind and in front is now accessible.
        var authored=data.GetProperty("pieces").EnumerateArray().ToArray();
        foreach(var id in new[]{"east/back-left","east/back-right","east/front-left","east/front-right"})
        {
            var index=Array.FindIndex(authored,p=>p.GetProperty("id").GetString()==id);
            var definition=authored[index];var footprint=definition.GetProperty("footprint").GetProperty("ellipse");
            var foot=P(definition)+new Vector2(footprint[0].GetSingle(),footprint[1].GetSingle());
            if(index<0||grid.Can(foot)||Math.Abs(pieces[index].Foot-foot.Y)>3)throw new InvalidOperationException("Appui/profondeur du poteau "+id);
        }
        foreach(var at in new[]{new Vector2(1345,507),new(1308,782),new(1460,500),new(1550,550)})
            if(!grid.Can(at)||grid.Path(pos,at).Length==0)throw new InvalidOperationException("Sol libre de l’auvent resté bloqué : "+at);
        var seatIndex=Array.FindIndex(authored,p=>p.GetProperty("id").GetString()=="west-seat");
        if(pieces[seatIndex].Art.Key>=actors.Single(a=>a.Id=="iria").Art.Key)
            throw new InvalidOperationException("Iria doit rester devant son propre siège.");
        VerifyPropGeometry(authored);

        var desk=authored.Single(p=>Str(p,"id")=="desk/desk");
        var jar=authored.Single(p=>Str(p,"id")=="pot");
        if(F(desk,"w")>170||F(desk,"h")>100||F(jar,"h")>80||
            !BasilePoseIsComplete(false))
            throw new InvalidOperationException("Échelle du mobilier ou cadrage complet de Basile invalides.");
        GD.Print("CAMP_DEPTH_FOOTPRINTS_OK : mobilier réduit, empreintes recalées, auvent accessible, quatre poteaux solides, assise ancrée.");
        var west=pieces[Array.FindIndex(authored,p=>Str(p,"id")=="west/tent")];
        var test=Register(new Sprite2D(),Order(west.Foot-1));Sort();
        if(test.Sprite.ZIndex>=west.Art.Sprite.ZIndex)throw new Exception("Occlusion arrière");
        test.Key=Order(west.Foot);Sort();
        if(test.Sprite.ZIndex<=west.Art.Sprite.ZIndex)throw new Exception("Occlusion avant");
        all.Remove(test);test.Sprite.QueueFree();Sort();
        Interact(sites["basile"]);Dismiss();
        if(phase!=0)throw new Exception("Échap ne doit pas valider une conversation.");
        foreach(var id in new[]{"basile","hizumi","siblings","basile"}){
            if(id is "hizumi" or "siblings" || id=="basile"&&phase==3)VerifyConversationStage(id);
            else {Interact(sites[id]); while(dialog!=""){pageTime=999;Advance();}}
            Layout();hud.VerifyMarkers();
        }
        if(phase!=4)throw new Exception("Progression du Camp");
        VerifyResidentDialogues();
        notebook.Verify(4);
        VerifyCampPickups();
        var restBag=NativeProfile.Inventory;var restTime=NativeProfile.WorldTime.Export();var restPos=pos;var restArrival=arrivalStage;
        try
        {
            var wounded=restBag.Export();
            NativeProfile.Inventory=NativePrologueInventory.Restore(wounded with {Vitality=1,Mana=0,Companions=wounded.Companions!.Select(c=>c with {Vitality=1,Mana=0}).ToArray()});
            arrivalStage=ArrivalCompleted;pos=sites["camp-rest"].Stand;
            if(!grid.Can(pos)||grid.Path(restPos,pos).Length==0||!CanInteract(sites["camp-rest"]))throw new Exception("Tente de repos inaccessible.");
            Interact(sites["camp-rest"]);Dismiss();
            if(NativeProfile.Inventory.VitalityFor("porteur")!=1||NativeProfile.WorldTime.Export()!=restTime)throw new Exception("Repos annulé consommé.");
            Interact(sites["camp-rest"]);while(dialog!=""){pageTime=999;Advance();}
            foreach(var key in new[]{"porteur","mina","thomas","mane"})
                if(NativeProfile.Inventory.VitalityFor(key)!=NativeProfile.Inventory.MaxVitalityFor(key)||NativeProfile.Inventory.ManaFor(key)!=NativeProfile.Inventory.MaxManaFor(key))
                    throw new Exception("Le repos doit restaurer le groupe.");
            if(NativeProfile.WorldTime.Day!=restTime.Day+1||NativeProfile.WorldTime.Elapsed!=0)throw new Exception("Le repos doit avancer à l’aube.");
            GD.Print("CAMP_REST_NATIVE_OK");
        }
        finally{NativeProfile.Inventory=restBag;NativeProfile.WorldTime.Restore(restTime);pos=restPos;arrivalStage=restArrival;}
        var snapshot=new CampSave(1,pos.X,pos.Y,phase,follow);
        var saved=Encode(snapshot);
        if (!TryDecode(saved,out var roundtrip) || roundtrip!=snapshot || TryDecode(Encode(snapshot with{Version=2}),out _))throw new Exception("Contrat de sauvegarde");
        GD.Print("CAMP_SMOKE_OK : décor 205×16, parcours, occlusion, dialogues, caméra scénarisée, domaine C#.");
    }
    void VerifyCampSharedNotices()
    {
        var previousQueue=NativeProfile.QuestNotices;var oldNotice=notice;var oldTime=noticeTime;var oldImmediate=noticeImmediate;
        try
        {
            NativeProfile.QuestNotices=new QuestNoticeQueue();
            Say("Information de test du Camp");Say("Information de test du Camp");
            var queue=NativeProfile.QuestNotices;
            if(queue.PendingCount!=1)throw new Exception("Information du Camp absente ou dupliquée.");
            queue.Tick(0,true);
            if(queue.VisibleNotices.Single().Remaining!=QuestNoticeQueue.DisplayDuration||!queue.VisibleNotices.Single().Notice.Information)
                throw new Exception("Information du Camp hors du registre partagé.");
            Say("Refus de test du Camp",immediate:true);
            if(queue.PendingCount!=0||!noticeImmediate||noticeTime<=0)throw new Exception("Alerte contextuelle retardée.");
            GD.Print("CAMP_SHARED_NOTICES_OK");
        }
        finally{NativeProfile.QuestNotices=previousQueue;notice=oldNotice;noticeTime=oldTime;noticeImmediate=oldImmediate;}
    }
    Art Register(Sprite2D sprite,long key){var v=new Art{Sprite=sprite,Key=key,Sequence=all.Count};all.Add(v);return v;}
    Sprite2D ImageSprite(Texture2D tex,Vector2 pt,Vector2 size,int z=0){
        var s=new Sprite2D{Texture=tex,Centered=false,Position=pt,Scale=size/tex.GetSize(),ZIndex=z};world.AddChild(s);return s;
    }
    Sprite2D Sprite(string tex,Vector2 pt,Vector2 size,int z=0)=>ImageSprite(Tex(tex),pt,size,z);
    static ImageTexture Radial(Color tint,int n){
        var im=Image.CreateEmpty(n,n,false,Image.Format.Rgba8);
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            var a=Mathf.Clamp(1-new Vector2(2f*x/(n-1)-1,2f*y/(n-1)-1).Length(),0,1);
            im.SetPixel(x,y,new Color(tint,tint.A*a*a));
        }
        return ImageTexture.CreateFromImage(im);
    }
    Actor Hero(string id,string site,Vector2 point,int r,bool mirror){
        var tx=Tex(ExplorationCharsets.WalkPath(id));
        var sprite=ImageSprite(new AtlasTexture{Atlas=tx,Region=new Rect2(0,128*r,128,128)},point,Vector2.One);
        ExplorationCharsets.Configure(sprite);
        return new(id,site,Register(sprite,Order(point.Y)),point,r,mirror,true,extent.X*.09f);
    }
    void Sort(){
        int z=-1024;
        foreach(var v in all.OrderBy(x=>x.Key).ThenBy(x=>x.LayerOrder).ThenBy(x=>x.Sequence))v.Sprite.ZIndex=z++;
    }
    void IntegratedLight(Sprite2D sprite,Vector2 foot)
    {
        float local=0;
        foreach(var p in pieces)if(p.Glow!=null)local=Math.Max(local,.62f*Mathf.Max(0,1-foot.DistanceTo(p.At)/175f));
        if(player!=null&&sprite!=player.Art.Sprite)local=Math.Max(local,.45f*Mathf.Max(0,1-foot.DistanceTo(pos)/95f));
        characterLight.Apply(sprite,foot/extent,local);
    }
    void Place(Actor a,Vector2 pt,int r,bool mirror,int frame)
    {
        var sprite=a.Art.Sprite;
        float blend=Mathf.Clamp((zoom-1)/(FollowZoom-1),0,1);
        var perspective=Mathf.Lerp(.8f+.3f*Mathf.Clamp((pt.Y-300)/555,0,1),1,blend);
        float size=a.Size*Mathf.Lerp(1,perspective,.45f)/RoomScale;
        if(a.Hero)ExplorationCharsets.Place(sprite,pt,size,r,frame,mirror);
        else CampMobileCharsets.Place(sprite,a.Id,pt,size,r,frame,mirror);
        a.Art.Key=Order(a.Id=="iria"?599:pt.Y);
        IntegratedLight(sprite,pt);
    }
    // The full authored cell is checked in both smoke paths: Basile must
    // retain his actual standing/report pose, not a crop of the old sheet.
    bool BasilePoseIsComplete(bool staged)
    {
        var actor=actors.Single(a=>a.Id=="basile");
        var sprite=actor.Art.Sprite;
        var atlas=(AtlasTexture)sprite.Texture;
        int cell=ExplorationCharsets.Cell,frame=CampMobileCharsets.StaticFrame(actor.Id,staged);
        if(atlas.Region!=new Rect2(frame*cell,0,cell,cell))return false;
        using var img=atlas.Atlas.GetImage();
        if(img.IsCompressed())img.Decompress();
        img.Convert(Image.Format.Rgba8);
        var b=ExplorationCharsets.Coverage(img.GetData(),img.GetWidth(),frame*cell,0,cell,cell);
        if(b.Opaque<100||b.Top<2||b.Left<1||b.Right>cell-1||Math.Abs(b.Bottom-ExplorationCharsets.FootY)>2)return false;
        var expectedFoot=staged?conversationFeet[actor.Id]:ActorFoot(actor);
        var anchor=sprite.Position+new Vector2(ExplorationCharsets.FootX,ExplorationCharsets.FootY)*sprite.Scale;
        float blend=Mathf.Clamp((zoom-1)/(FollowZoom-1),0,1);
        float perspective=Mathf.Lerp(.8f+.3f*Mathf.Clamp((expectedFoot.Y-300)/555,0,1),1,blend);
        float intendedScale=actor.Size*Mathf.Lerp(1,perspective,.45f)/RoomScale/cell;
        return anchor.DistanceTo(expectedFoot)<.1f&&sprite.Scale.DistanceTo(Vector2.One*intendedScale)<.0001f;
    }
    void VerifyResidents()
    {
        foreach(var a in actors.Where(a=>!a.Hero))
        {
            var tex=((AtlasTexture)a.Art.Sprite.Texture).Atlas;
            CampMobileCharsets.Verify(a.Id,tex);
        }
        GD.Print("CAMP_RESIDENT_CHARSETS_OK : 5 planches, 2 cycles 2D à 8 poses, 3 planches statiques, même ancre 128px, contacts et cadrage contrôlés.");
    }
    void VerifyNpcProximity()
    {
        var original=pos;
        var target=sites["basile"];
        var basile=actors.Single(a=>a.Id=="basile");
        int checkedSides=0;
        foreach(var direction in new[]{Vector2.Left,Vector2.Right,Vector2.Up,Vector2.Down})
        {
            var point=basile.Fixed+direction*48;
            if(!grid.Can(point))throw new Exception("Le côté de Basile doit être accessible : "+point);
            pos=point;Layout();
            _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
            if(dialog!="basile")throw new Exception("Interaction E depuis un côté de Basile indisponible : "+point);
            Dismiss();checkedSides++;
        }
        pos=basile.Fixed+Vector2.Left*130;Layout();
        var center=basile.Art.Sprite.Position+basile.Art.Sprite.Texture.GetSize()*basile.Art.Sprite.Scale*.5f;
        if(InteractiveAt(center)!=target)throw new Exception("Le clic sur Basile doit cibler son sprite entier.");

        _Input(new InputEventKey{Keycode=Key.E,Pressed=true});
        if(dialog=="basile")throw new Exception("Basile répond hors de sa zone de proximité.");
        Dismiss();
        Approach(target);
        for(int i=0;i<500&&dialog=="";i++)_Process(.05);
        if(dialog!="basile"||InteractionDistance(target,pos)>=NpcInteractionRadius)throw new Exception("L’approche automatique de Basile doit atteindre son cercle réel.");
        Dismiss();
        // Same live center for every resident (including a moving Silas and
        // seated Iria) and for each of the two siblings sharing a site.
        var oldTime=silasClock;
        int actorSides=0;
        foreach(var actor in actors)
        {
            foreach(float time in actor.Id=="silas"?new[]{0f,2.4f,4.8f,7.5f,10f,12.5f}:new[]{oldTime})
            {
                silasClock=time;Layout();
                var site=sites[actor.Site];var centerFoot=InteractionFoot(actor);int sides=0;
                foreach(var point in new[]{48f,InteractionApproach.Radius-1}.SelectMany(radius=>InteractionApproach.Ring(centerFoot,radius,24)))
                {
                    if(!grid.Can(point))continue; // a real prop may block one side
                    pos=point;
                    bool clear=actor.Id=="iria"?ExplorationMovement.Clear(point,centerFoot,p=>propGeometry.CanContact(p,"west-seat")):
                        ExplorationMovement.Clear(point,grid.Can(centerFoot)?centerFoot:Stand(site),grid.Can);
                    if(clear&&!CanInteract(site))throw new Exception("Le cercle ne suit pas le personnage : "+actor.Id+" / "+point);
                    if(!clear&&IsActorSite(site)&&VisibleActors(site).Count()==1&&CanInteract(site))throw new Exception("Interaction à travers un obstacle : "+actor.Id);
                    if(clear)sides++;
                }
                if(sides==0)throw new Exception("Aucun côté accessible pour "+actor.Id+" / temps="+time);
                actorSides+=sides;
            }
        }
        silasClock=oldTime;pos=original;Layout();
        GD.Print($"CAMP_NPC_PROXIMITY_OK : {checkedSides} directions autour de Basile, {actorSides} appuis testés autour des PNJ et compagnons.");

    }

    readonly ExplorationCharsets.Attention silasLook=new(),anselmeLook=new();
    float airDelta;
    void Layout(){
        world.Scale=Vector2.One*zoom;
        var cameraFocus=arrivalInputLocked?arrivalFocus:ConversationPlaced?conversationFocus:pos;
        world.Position=new(Mathf.Clamp(extent.X/2-cameraFocus.X*zoom,extent.X*(1-zoom),0),Mathf.Clamp(extent.Y/2-cameraFocus.Y*zoom,extent.Y*(1-zoom),0));
        if(!arrivalInputLocked&&!ConversationPlaced&&!stageTransition&&!demo)
            explorationCamera.Apply(world,extent,extent,pos,airDelta,reducedTutorialMotion,ExplorationCameraProfile.Middle);
        else explorationCamera.Suspend();
        var view=new Vector2(Mathf.Clamp((cameraFocus.X/extent.X-.5f)/.413f,-1,1),Mathf.Clamp((cameraFocus.Y/extent.Y-.5f)/.376f,-1,1))*1.56f;
        forest.Position=extent*new Vector2(-.095f,-.12f)+view*extent*new Vector2(.03332f,.0315f);
        haze.Position=new Vector2(245,192)+view*new Vector2(15,9);
        foreach(var p in pieces){
            var s=p.Art.Sprite;var left=p.At-new Vector2(p.Size.X/2,p.Size.Y);
            var drift=-view*extent*new Vector2(.0975f,.0946f)*p.Drift;
            var slope=p.Drift==0&&p.Reveal==null&&p.Relief!=0?(p.Relief+.7f)/3200f:0;
            var shear=view.X*163*slope;
            if(!reducedTutorialMotion && p.Reveal!=null)shear+=.012f*Veilles.Breeze(p.At.X,elapsed);var sy=1+view.Y*89*slope;
            var origin=new Vector2(p.Size.X/2,p.Size.Y+p.Pivot);
            var u=p.Size/s.Texture.GetSize();
            s.Transform=new Transform2D(new Vector2(u.X,0),new Vector2(shear*u.Y,sy*u.Y),
                left+drift-new Vector2(shear*origin.Y,(sy-1)*origin.Y));
            s.FlipH=p.Flip;
            if(p.Reveal!=null){
                float amount=.78f*Mathf.Clamp((p.Foot-pos.Y)/20,0,1);
                var focus=pos-left-new Vector2(0,extent.X*.028f);
                if(p.Flip)focus.X=p.Size.X-focus.X;
                p.Reveal.SetShaderParameter("amount",amount);p.Reveal.SetShaderParameter("focus",focus);
            }
            if(p.Glow!=null)p.Glow.Modulate=new Color(1,1,1,reducedTutorialMotion?.65f:.65f+.19f*Mathf.Sin(elapsed*3+p.At.X)+.06f*Veilles.Breeze(p.At.X,elapsed));
        }
        foreach(var pickup in pickups.Values)pickup.Sprite.Visible=PickupAvailable(pickup.Site.Id);
        LayoutVeil();
        int body=0;
        var wave=(silasClock%16);var t=SilasProgress(silasClock);
        foreach(var a in actors){
            var joined=a.Site=="hizumi"&&phase>=2||a.Site=="siblings"&&phase>=3;
            bool staged=TryConversationPose(a,out var stagedFoot,out var stagedRow,out var stagedFlip);
            a.Art.Sprite.Visible=!joined||staged;
            var at=ActorFoot(a);
            bool porter=a.Id=="silas";
            int actorRow=a.Row;bool actorFlip=a.Flip;int actorFrame=0;
            if(porter)
            {
                bool returning=wave>=8;
                var direction=SilasPatrolOffset*(returning?-1:1);
                bool walking=!silasYielding&&SilasWalkingAt(silasClock);
                (actorRow,actorFlip)=Facing(silasLook.Face(direction,pos-at,NpcInteractionRadius,airDelta,
                    !walking&&!staged&&!reducedTutorialMotion&&!arrivalInputLocked));
                float distance=SilasPatrolOffset.Length()*(returning?2-t:t);
                actorFrame=CampMobileCharsets.Frame(distance,walking);
            }
            if(a.Id=="anselme")
            {
                (actorRow,actorFlip)=Facing(anselmeLook.Face(anselmeFacing,pos-at,NpcInteractionRadius,airDelta,
                    !anselmeWalking&&!staged&&!reducedTutorialMotion&&!arrivalInputLocked));
                actorFrame=CampMobileCharsets.Frame(anselmeStride,anselmeWalking);
            }
            if(staged){at=stagedFoot;actorFrame=0;}
            if(!a.Hero&&!CampMobileCharsets.IsMobile(a.Id))
                actorFrame=CampMobileCharsets.StaticFrame(a.Id,staged,dialog!=""&&dialog==a.Site);
            Place(a,at,staged?stagedRow:actorRow,staged?stagedFlip:actorFlip,actorFrame);

            feet[body++]=new(a.Id=="iria"?new Vector2(at.X,599):at,joined&&!staged?0:a.Size*.28f/RoomScale,0);
        }
        int frame=ExplorationCharsets.Frame(stride,appearance.X>.01f);
        Place(player,pos,row,flip,frame);
        quickCampArts?.Layout(pos,player.Art.Sprite,airDelta,applyLight:(sprite,at)=>{quickCampCaster.Key=Order(at.Y);IntegratedLight(sprite,at);});
        campLife.Update(airDelta,pos,!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen&&!traveling,assignDepth:false);
        for(int i=0;i<faunaDepth.Count;i++)faunaDepth[i].Key=Order(campLife.Animals[i].Ground.Y);
        var depthHash=new HashCode();depthHash.Add(player.Art.Key);if(quickCampCaster!=null)depthHash.Add(quickCampCaster.Key);foreach(var a in actors)depthHash.Add(a.Art.Key);
        // An ambience placement may move every frame but the renderer only
        // needs a new full sort when its relative position among the existing
        // registered planes changes. Keep raw feet for actual occlusion order.
        foreach(var a in faunaDepth)
        {
            int rank=0;
            foreach(var other in all)
                if(other.Key<a.Key||other.Key==a.Key&&other.Sequence<a.Sequence)rank++;
            depthHash.Add(rank);
        }
        int sortHash=depthHash.ToHashCode();
        if(sortHash!=lastDepth){lastDepth=sortHash;Sort();}
        LayoutCampPassages();
        hud.LayoutMarkers();
        feet[body]=new(pos,41/RoomScale,0);
        var hand=pos+ExplorationCharsets.PorteurLantern(row,frame,player.Art.Sprite.Scale.X,flip);
        campAir.Update(airDelta,feet,new MapAtmosphere.Lamp(hand,new Vector2(hand.X,pos.Y),player.Art.Sprite.ZIndex+1,new Color(1,.53f,.16f,.31f)));
        airDelta=0;
    }
    Vector2 Stand(Site s)
    {
        if(s.Id=="anselme"&&arrivalAnselmeFoot.HasValue)
        {
            var approach=AnselmeFoot+new Vector2(24,-8);
            return grid.Can(approach)?approach:AnselmeFoot;
        }
        if(s.Id!="silas")return s.Stand;
        return ActorFoot(actors.First(a=>a.Id=="silas"));
    }
    public override void _Process(double delta){
        if(player==null||traveling)return;
        float dt=(float)Math.Min(delta,.05);elapsed+=dt;pageTime+=dt;noticeTime-=dt;
        if(zoomSince>=0){var u=Mathf.Clamp((elapsed-zoomSince)/.32f,0,1);zoom=Mathf.Lerp(zoomFrom,follow?FollowZoom:1,u*u*(3-2*u));if(u>=1)zoomSince=-1;}
        airDelta=dt;
        if(!ConversationActive&&dialog==""&&!arrivalInputLocked&&!notebook.IsOpen&&!quickCampArts.IsOpen)veil.Advance(dt);
        if(demo && !arrivalInputLocked)
        {
            if(ArrivalDialog && pageTime>pages[page].Text.Length/34f+2)Advance();
            if(dialog=="" && arrivalStage==ArrivalCompleted)
            {
                if(tour==0)Go(sites["basile"].Stand,null);
                tour+=dt;
                if(tour>=2 && !follow){zoomFrom=zoom;zoomSince=elapsed;follow=true;}
                if(tour>10){GD.Print("Prologue filmé jusqu’au camp");GetTree().Quit();}
            }
        }
        var old=pos;
        notebookButton.Disabled=arrivalInputLocked||ConversationActive||dialog!="";
        artsButton.Disabled=notebookButton.Disabled||!veil.Unlocked;
        if(!artsButton.Disabled&&artsButton.TooltipText==NativeProfile.ArtsLockedReason)
            artsButton.TooltipText=$"Palette rapide des Arts ({GameControls.Label(GameControls.Arts)})";
        menuButton.Disabled=notebookButton.Disabled;
        if(stageTransition){TickConversationFade(dt);old=pos;}
        else if(arrivalInputLocked)TickArrivalPresentation(dt);
        else if(!ConversationActive&&dialog==""&&!notebook.IsOpen&&!quickCampArts.BlocksMovement){
            UpdateCampPeople(dt);
            var dir=ExplorationMovement.Direction();
            if(dir!=Vector2.Zero){route.Clear();pending=null;preferredContact=null;var start=pos;pos=ExplorationMovement.MovePlayer(pos,dir,dt*WalkSpeed,p=>CanWalkAmongPeople(start,p),NativeProfile.Inventory,NativePrologueInventory.ExplorationParty(phase),dt:dt);
            }else{
                WalkQueued(dt);
                if(pending!=null)
                {
                    var s=pending;
                    if(CanInteract(s)&&(route.Count==0||IsActorSite(s))){pending=null;Interact(s);}
                    else if(route.Count==0){pending=null;Approach(s);}
                }
            }
            if(traveling)return;
            if(dialog==""&&!traveling&&phase==4&&ExplorationPassageSequence.Reached(old,pos,Stand(sites["ruin"]),grid)){TravelFromCamp(sites["ruin"]);return;}
            if(dialog==""&&!traveling&&arrivalStage==ArrivalCompleted&&ExplorationPassageSequence.Reached(old,pos,WestEntryFromClearing,grid)){TravelFromCamp(sites["clearing-return"]);return;}
            var isSouth=pos.X<=220&&pos.Y>=820;
            if(isSouth&&!wasSouth&&arrivalStage==0&&phase==0&&domainAtSouth())Interact(sites["anselme"]);
            wasSouth=isSouth;
        }
        var d=pos-old;appearance.X=d.Length();
        if(appearance.X>.01){stride+=appearance.X*RoomScale;Face(d);}
        Layout();hud.QueueRedraw();
        bool domainAtSouth()=>dialog=="";
    }
    ExplorationPassageSequence.Walk CampLeg(Vector2 from,Vector2 to)=>
        new(world,player.Art.Sprite,grid,from,to,
            at=>all.Where(a=>a.Key<=Order(at.Y)).Select(a=>a.Sprite.ZIndex).DefaultIfEmpty(-1024).Max(),IntegratedLight);
    void TravelFromCamp(Site exit)
    {
        if(traveling||dialog!=""||exit.Id=="ruin"&&phase!=4||!ExplorationPassageSequence.InReach(pos,Stand(exit),grid))return;
        traveling=true;route.Clear();pending=null;hud.LayoutMarkers();hud.QueueRedraw();notebookButton.Hide();quickCampArts.CancelContext();if(veil.Active)veil.Toggle();
        var target=exit.Id=="ruin"?NativePrologueTravel.Destination("temple",NativePrologueTravel.TempleEntrance,phase,ArrivalCompleted):
            NativePrologueTravel.Destination("clearing",NativePrologueTravel.ClearingEast,phase,ArrivalCompleted);
        NativePrologueTravel.Pass(GetTree(),target,CampLeg(pos,Stand(exit)));
    }
    void Face(Vector2 direction)
    {
        if(direction.LengthSquared()<.0001f)return;
        (row,flip)=Facing(direction);
    }
    static (int Row,bool Flip) Facing(Vector2 direction)
    {
        int[] dirs=[0,1,2,4,3];
        return (dirs[(int)Mathf.Round(Mathf.Atan2(Mathf.Abs(direction.X),direction.Y)*4/Mathf.Pi)],direction.X<0);
    }
    void WalkQueued(float dt)
    {
        var start=pos;
        // A patrol may have stepped across a path since it was computed.
        // Preserve the click's destination and route around the new contact
        // instead of abandoning the journey at the first occupied point.
        Vector2? target=route.Count>0?route.Last():null;
        pos=ExplorationMovement.FollowPlayer(pos,route,WalkSpeed*dt,arrivalInputLocked?grid.Can:p=>CanWalkAmongPeople(start,p),out _,arrivalInputLocked?null:NativeProfile.Inventory,NativePrologueInventory.ExplorationParty(phase),dt:dt);
        if(!arrivalInputLocked&&pending==null&&target is {} goal&&route.Count==0&&pos.DistanceSquaredTo(goal)>.01f)
        {
            foreach(var step in PersonAwarePath(pos,goal))route.Enqueue(step);
        }
    }
    static Vector2 WalkPath(Vector2 point,Queue<Vector2> path,float budget)
    {
        while(budget>0&&path.TryPeek(out var step)){
            var gap=point.DistanceTo(step);
            if(gap<=budget){path.Dequeue();point=step;budget-=gap;}
            else{point=point.MoveToward(step,budget);budget=0;}
        }
        return point;
    }
    public override void _Input(InputEvent e){
        if(hud!=null&&!traveling&&!arrivalInputLocked&&!stageTransition&&!ConversationActive&&dialog==""&&!notebook.IsOpen&&!quickCampArts.BlocksMovement&&explorationCamera.Handle(e,ExplorationCameraProfile.Middle)){GetViewport().SetInputAsHandled();return;}
        if(hud==null || traveling || arrivalInputLocked || stageTransition || e is InputEventKey k0&&(!k0.Pressed||k0.Echo))return;
        if(dialog==""&&quickCampArts.HandleInput(e))return;
        if(dialog==""&&notebook.HandleHotkey(e))return;
        if(notebook.IsOpen)return;
        if(dialog==""&&e is InputEventMouseButton click&&
            (notebookButton.GetGlobalRect().HasPoint(click.Position)||artsButton.GetGlobalRect().HasPoint(click.Position)||menuButton.GetGlobalRect().HasPoint(click.Position)||notebook.QuestHudContains(click.Position)))return;
        if(e is InputEventKey k){
            if(k.IsActionPressed(GameControls.Cancel)&&dialog==""){OpenPause();return;}
            if(dialog=="pause"){
                if(k.IsActionPressed(GameControls.Cancel))Dismiss();
                else if(k.IsActionPressed(GameControls.Save))OpenManualSave();
                else if(GameControls.Interact(k)&&GetViewport().GuiGetFocusOwner() is Button b)b.EmitSignal(Button.SignalName.Pressed);
                return;
            }
            if(dialog!=""){
                if(k.IsActionPressed(GameControls.Cancel)&&!ArrivalDialog)Dismiss();
                if(GameControls.Advance(k))Advance();
                return;
            }
            if(k.IsActionPressed(GameControls.Save)){OpenManualSave();return;}
            if(k.Keycode==Key.F9){Say("Choisissez la sauvegarde à charger depuis l’écran titre.",immediate:true);return;}
            if(k.Keycode==Key.Enter&&notebook.QuestHudFocused())return;
            if(k.Keycode is Key.E or Key.Enter){var n=Nearby(interactionsOnly:true);if(n!=null)Interact(n);return;}
        }
        if(e is not InputEventMouseButton {ButtonIndex:MouseButton.Left,Pressed:true})return;
        if(dialog=="pause")return; // the native menu owns the click
        if(dialog!=""){Advance();return;}
        var p=world.GetLocalMousePosition();
        var target=InteractiveAt(p);
        if(target!=null){Approach(target);return;}
        Go(p,null);
    }
    const float NpcInteractionRadius=InteractionApproach.Radius;

    Vector2 ActorFoot(Actor actor)
    {
        if(conversationFeet.TryGetValue(actor.Id,out var staged))return staged;
        if(actor.Id=="anselme")return AnselmeFoot;
        if(actor.Id=="silas")
        {
            return SilasFoot(silasClock,actor);
        }
        return actor.Fixed;
    }
    Vector2 InteractionFoot(Actor actor)=>actor.Id=="iria"?new Vector2(actor.Fixed.X,599):ActorFoot(actor);

    IEnumerable<Actor> VisibleActors(Site site)=>actors.Where(a=>a.Site==site.Id&&a.Art.Sprite.Visible);
    float InteractionDistance(Site site,Vector2 point)
    {
        if(pickups.ContainsKey(site.Id)||site.Id is "ruin" or "clearing-return" or "camp-rest")
            return Stand(site).DistanceTo(point);
        // Mina and Satyr share a conversation, but each has a real circle.
        return VisibleActors(site).Select(a=>InteractionFoot(a).DistanceTo(point)).DefaultIfEmpty(float.PositiveInfinity).Min();
    }
    bool IsActorSite(Site site)=>!pickups.ContainsKey(site.Id)&&site.Id is not ("ruin" or "clearing-return" or "camp-rest");
    bool CanInteractAt(Site site,Vector2 from)
    {
        if(!Available(site))return false;
        if(!IsActorSite(site))return InteractionApproach.Reaches(from,Stand(site),grid);
        return VisibleActors(site).Any(actor=>
        {
            var anchor=InteractionFoot(actor);
            if(actor.Id=="iria")return InteractionApproach.Reaches(from,anchor,p=>propGeometry.CanContact(p,"west-seat"));
            // Some static residents stand alongside a prop, with a specific
            // accessible counter-side stand. Only use that fallback when their
            // own foot is not on the navigation surface.
            return InteractionApproach.Within(from,anchor)&&
                (grid.Can(anchor)?ExplorationMovement.Clear(from,anchor,grid.Can):
                    grid.Can(Stand(site))&&ExplorationMovement.Clear(from,Stand(site),grid.Can));
        });
    }
    bool CanInteract(Site site)=>CanInteractAt(site,pos);
    Site? InteractiveAt(Vector2 p)
    {
        var worldPoint=world.ToGlobal(p);
        var hit=actors.Where(a=>a.Site!=""&&a.Art.Sprite.Visible&&Available(sites[a.Site])&&
            a.Art.Sprite.GetRect().HasPoint(a.Art.Sprite.ToLocal(worldPoint))&&a.Art.Sprite.IsPixelOpaque(a.Art.Sprite.ToLocal(worldPoint)))
            .OrderByDescending(a=>a.Art.Sprite.ZIndex).FirstOrDefault();
        if(hit!=null)return sites[hit.Site];
        return sites.Values.Where(Available).Where(s=>pickups.TryGetValue(s.Id,out var pickup)
            ?pickup.Sprite.GetRect().HasPoint(pickup.Sprite.ToLocal(worldPoint))
            :s.Id is "ruin" or "clearing-return" or "camp-rest"&& (s.At.DistanceTo(p)<60||s.Id=="camp-rest"&&s.Stand.DistanceTo(p)<60))
            .OrderBy(s=>s.At.DistanceTo(p)).FirstOrDefault();
    }
    bool Available(Site s)=>s.Id=="camp-rest"?arrivalStage==ArrivalCompleted:pickups.ContainsKey(s.Id)?PickupAvailable(s.Id): !(s.Id=="hizumi"&&phase>=2||s.Id=="siblings"&&phase>=3);
    bool AutoPassage(Site site)=>site.Id=="ruin"&&phase==4||site.Id=="clearing-return"&&arrivalStage==ArrivalCompleted;
    Site? Nearby(bool interactionsOnly=false)
    {
        // Reopening a conversation at the same place should address the same
        // resident even if another NPC's circle also overlaps. Any movement
        // releases this preference; the nearest clear contact then wins again.
        if(preferredContact is {} selected&&CanInteract(selected))return selected;
        preferredContact=null;
        return sites.Values.Where(s=>CanInteract(s)&&(!interactionsOnly||!AutoPassage(s))).OrderBy(s=>InteractionDistance(s,pos)).FirstOrDefault();
    }
    void Approach(Site site)
    {
        preferredContact=null;
        if(!Available(site)){route.Clear();pending=null;return;}
        if(CanInteract(site)){Interact(site);return;}
        if(pickups.ContainsKey(site.Id)||site.Id is "ruin" or "clearing-return" or "camp-rest"){Go(Stand(site),site);return;}
        // NPC click chooses an accessible point on the live circle, nearest
        // the player; never routes to an unrelated fixed point behind a prop.
        var candidates=VisibleActors(site).SelectMany(a=>
        {
            var foot=InteractionFoot(a);
            var toward=(pos-foot).Normalized();
            if(toward==Vector2.Zero)toward=Vector2.Down;
            return new[]{40f,InteractionApproach.Radius-12}.SelectMany(radius=>InteractionApproach.Ring(foot,radius,16,toward));
        }).Where(p=>CanWalkAmongPeople(pos,p)).Where(p=>CanInteractAt(site,p))
            .OrderBy(p=>p.DistanceSquaredTo(pos)).ToArray();
        route.Clear();pending=null;
        foreach(var candidate in candidates)
        {
            var path=PersonAwarePath(pos,candidate);
            if(path.Length==0)continue;
            foreach(var step in path)route.Enqueue(step);
            pending=site;return;
        }
    }
    void Go(Vector2 at,Site? s){
        preferredContact=null;
        var path=PersonAwarePath(pos,at);if(path.Length==0)return;
        route.Clear();foreach(var p in path)route.Enqueue(p);pending=s;
    }
    void Say(string txt,float duration=3,bool immediate=false)
    {
        // Quest receipts and recruitment already have their authoritative
        // publication site. Other hints use the common stacked notice queue.
        if(!immediate&&txt is not (QuestNotification or "Hizumi a rejoint le groupe" or "Mina et Satyr ont rejoint le groupe")&&
            (notice!=txt||noticeTime<=0))NativeProfile.QuestNotices.Inform(txt);
        notice=txt;noticeTime=duration;noticeImmediate=immediate;
    }
    void Add(string name,string text,string? portrait=null){
        foreach(var p in NativeUi.Paginate(NativeProfile.Dialogue(text)))pages.Add(new(name,p,portrait));
    }
    void AddLines(string key){
        foreach(var l in data.GetProperty(key).EnumerateArray()){
            var sp=Str(l,"speaker");
            var resident=data.GetProperty("residents").EnumerateArray().FirstOrDefault(a=>Str(a,"id")==sp);
            if(resident.ValueKind==JsonValueKind.Object)Add(Str(resident,"name"),Str(l,"text"),Str(resident,"portrait"));
            else Add(Str(data.GetProperty("speakers"),sp),Str(l,"text"),Str(data.GetProperty("portraits"),sp));
        }
    }
    void Interact(Site s){
        if(ArrivalDialog||ConversationActive||!Available(s)||traveling)return;
        if(s.Id=="ruin"&&phase==4||s.Id=="clearing-return"&&arrivalStage==ArrivalCompleted){
            if(ExplorationPassageSequence.InReach(pos,Stand(s),grid)){TravelFromCamp(s);return;}
            Go(Stand(s),s);return;
        }
        route.Clear();pending=null;pages.Clear();
        if(pickups.TryGetValue(s.Id,out var pickup)){CollectPickup(pickup);return;}
        if(IsActorSite(s))preferredContact=s;
        var portrait=data.GetProperty("residents").EnumerateArray().Where(a=>Str(a,"id")==s.Id).Select(a=>Str(a,"portrait")).FirstOrDefault();
        switch(s.Id){
            case "camp-rest":Add("Repos","Dormir jusqu’à la prochaine aube ? Le groupe récupérera tous ses PV et PM. Entrée pour se reposer, Échap pour renoncer.");break;
            case "basile" when phase is 0 or 1 or 2:Add(s.Name,Str(data,"briefing"),portrait);break;
            case "basile" when phase==3:AddLines("basileReport");break;
            case "basile" when NativeProfile.Inventory.HasAlexPencil&&!NativeProfile.Inventory.AlexPencilReturned:PresentAlexPencil(s.Name,portrait);break;
            case "basile":Add(s.Name,"Descendez jusqu’au niveau le plus bas du temple.",portrait);break;
            case "hizumi" when phase==1:AddLines("hizumi");break;
            case "hizumi":Say("Parlez au Maître d’œuvre Basile.",immediate:true);return;
            case "siblings" when phase==2:AddLines("siblings");break;
            case "siblings":AddLines("early");break;
            case "iria" or "silas" or "nora":AddLines(s.Id+"Dialogue");break;
            case "anselme":
                foreach(var t in data.GetProperty("southAdvice").EnumerateArray())Add(s.Name,t.GetString()!,portrait);
                break;
            case "clearing-return":Say("Suivez les indications d’Anselme avant de repartir.",immediate:true);return;
            case "ruin" when phase<4:Say(ObjectiveText,immediate:true);return;
            case "ruin":Say(ObjectiveText,immediate:true);return;
        }
        if(pages.Count==0)pages.Add(new(s.Name,"",portrait));
        page=0;pageTime=0;dialog=s.Id=="basile"&&phase==4&&NativeProfile.Inventory.HasAlexPencil&&!NativeProfile.Inventory.AlexPencilReturned?AlexPencilConversation:s.Id;
        if(s.Id=="hizumi"&&phase==1||s.Id=="siblings"&&phase==2||s.Id=="basile"&&phase==3)BeginConversationStage(s.Id);
    }
    static string Encode(CampSave saved)=>JsonSerializer.Serialize(saved);
    bool TryDecode(string raw,out CampSave? result){
        result=null;
        try{
            var saved=JsonSerializer.Deserialize<CampSave>(raw);
            if(saved is not {Version:1,Phase:>=0 and <=4}||!float.IsFinite(saved.X)||!float.IsFinite(saved.Y)
                ||!grid.Can(new Vector2(saved.X,saved.Y))) return false;
            result=saved;return true;
        }catch(JsonException){return false;}
    }
    NativePrologueSave.Snapshot CampCheckpoint()=>new(NativePrologueSave.Version,"camp",NativeProfile.Name,pos.X,pos.Y,false,phase,CampArrival:arrivalStage,Bag:NativeProfile.Inventory.Export(),WorldTime:NativeProfile.WorldTime.Export());
    bool TryCampSave(bool showNotice)
    {
        if(NativePrologueSave.SuppressWrites)return true;
        bool saved=NativePrologueSave.Write(CampCheckpoint());
        if(showNotice||!saved)Say(saved?"Partie enregistrée sur ce PC.":"Impossible d’enregistrer la partie.",immediate:!saved);
        return saved;
    }
    void Save(bool showNotice=true)=>TryCampSave(showNotice);
    void OpenManualSave()
    {
        if(traveling||arrivalInputLocked||stageTransition||ConversationActive||notebook.IsOpen||quickCampArts.BlocksMovement||dialog!=""&&dialog!="pause")return;
        if(dialog=="pause")Dismiss();
        route.Clear();pending=null;NativeManualSaveOverlay.Open(this,CampCheckpoint());
    }
    void ReturnCampToTitle()
    {
        if(TryCampSave(false)){Dismiss();GetTree().ChangeSceneToFile(NativeProfile.MenuScene);}
        else{Dismiss();Say("Impossible d’enregistrer la partie. Réessayez avant de quitter.",immediate:true);}
    }
    void Restore(float x,float y,int nextPhase,bool cameraFollow,string? givenName,int savedArrival=0,NativePrologueInventory.Snapshot? bag=null){
        var recovered=grid.Recover(new(x,y),P(data.GetProperty("entrance")),160);
        NativeProfile.Name=givenName?.Trim()??"";NativeProfile.Inventory=NativePrologueInventory.Restore(bag);
        pos=recovered;phase=nextPhase;arrivalStage=savedArrival;follow=false;zoom=1;zoomSince=-1;route.Clear();pending=null;
        arrivalAnselmeFoot=arrivalStage==0?null:AnselmeWalkEnd;anselmeWalking=false;anselmeRoute.Clear();
        if(arrivalStage==ArrivalPending){wasSouth=true;BeginArrival();}
        Layout();
    }
    void OpenPause(){
        route.Clear();pending=null;pages.Clear();
        pages.Add(new("Menu du prologue","Enregistrer la partie, revenir à l’écran titre ou reprendre l’exploration.",null));
        dialog="pause";page=0;pageTime=999;
        campPause.PresentPause(notebook,Dismiss);
    }
    void EnterTempleFromFinalDialogue()
    {
        if(phase!=4||!ResourceLoader.Exists(NativeProfile.TempleScene)){
            GD.PushError("Raccord Camp–Temple manquant.");GetTree().Quit(1);return;
        }
        var gate=sites["ruin"];Go(Stand(gate),null);
        for(int i=0;i<1800&&!traveling;i++)_Process(.05);
        if(!traveling){GD.PushError("Raccord automatique du Temple inaccessible.");GetTree().Quit(1);}
        GD.Print("CAMP_AUTOMATIC_PASSAGE_OK : marche au seuil sans confirmer un dialogue.");
    }

    void Dismiss(){if(ArrivalDialog)return;if(dialog=="pause")campPause.Hide();if(ConversationActive){EndConversationStage(false);return;}if(dialog=="anselme"&&page>0)Say(Str(data,"cameraReminder"),6.5f);dialog="";pages.Clear();}
    void Advance(){
        if(dialog==""||stageTransition)return;
        if(NativeUi.VisibleCharacters(pages[page].Text,pageTime)<pages[page].Text.Length){pageTime=999;return;}
        if(page+1<pages.Count){page++;pageTime=0;if(dialog=="anselme")Say(Str(data,"cameraReminder"),6.5f);return;}
        var ended=dialog;
        if(ArrivalDialog){AdvanceArrival();return;}
        if(ConversationActive){EndConversationStage(true);return;}
        Dismiss();
        if(ended=="camp-rest")
        {
            NativeProfile.Inventory.RestoreAtInn(["porteur","mina","thomas","mane"]);
            NativeProfile.WorldTime.NextDawn();
            Save(showNotice:false);Say("Le groupe est reposé.",immediate:true);return;
        }
        if(ended==AlexPencilConversation){ReceiveAlexPencilReward();return;}
        if(ended=="pause"){ReturnCampToTitle();return;}

        if(ended=="basile"){int before=phase;if(phase==0)phase=1;if(before!=phase)Save(showNotice:false);}
    }
    sealed partial class CampHud(Camp c):Node2D{
        readonly Dictionary<string,Texture2D> portraits=[];
        readonly Label main=QuestUi.CreateMarker("!","CampMainQuestMarker"),
            secondary=QuestUi.CreateMarker("?","CampSecondaryQuestMarker"),reaction=QuestUi.CreateMarker("!","CampReactionMarker");
        public override void _Ready(){AddChild(main);AddChild(secondary);AddChild(reaction);}
        static Vector2 Head(Actor a)=>a.Art.Sprite.Position+new Vector2(a.Art.Sprite.Texture.GetWidth()*a.Art.Sprite.Scale.X*.5f,0);
        internal void LayoutMarkers()
        {
            main.Hide();secondary.Hide();reaction.Hide();
            if(c.stageTransition||c.traveling)return;
            var viewport=c.GetViewportRect().Size;
            if(c.arrivalInputLocked)
            {
                QuestUi.PlaceMarker(reaction,c.world.Transform,Head(c.player),viewport,c.arrivalCalled,offset:4);
                return;
            }
            if(c.ConversationActive||c.dialog!=""||c.notebook.IsOpen||c.quickCampArts.BlocksMovement)return;
            string target=c.phase switch{1=>"hizumi",2=>"siblings",_=>"basile"};
            var actor=c.phase<4?c.actors.FirstOrDefault(a=>a.Site==target&&a.Art.Sprite.Visible):null;
            var hovered=c.InteractiveAt(c.world.GetLocalMousePosition())??c.Nearby();
            float Offset(Actor a)=>hovered?.Id==a.Site?54:8;
            if(actor!=null)
            {
                main.Text=c.phase==3?"?":"!";
                QuestUi.PlaceMarker(main,c.world.Transform,Head(actor),viewport,true,offset:Offset(actor));
            }
            // Avoid two overlaid symbols on Basile when the main quest and
            // the crayon are simultaneously eligible; the interaction still
            // opens the existing quest-specific conversation first.
            if(NativeProfile.Inventory.HasAlexPencil&&c.actors.FirstOrDefault(a=>a.Site=="basile"&&a.Art.Sprite.Visible) is {} basile)
            {
                if(actor==basile&&main.Visible)main.Text="?";
                else QuestUi.PlaceMarker(secondary,c.world.Transform,Head(basile),viewport,true,offset:Offset(basile));
            }
        }
        internal void VerifyMarkers()
        {
            foreach(var marker in new[]{main,secondary,reaction})
                if(marker.CustomMinimumSize!=QuestUi.MarkerSize||marker.GetThemeFontSize("font_size")!=22||marker.MouseFilter!=Control.MouseFilterEnum.Ignore)
                    throw new Exception("Repère de Camp non normalisé.");
            LayoutMarkers();
            if(c.phase<4&&!c.arrivalInputLocked&&c.dialog==""&&!c.notebook.IsOpen)
            {
                string site=c.phase switch{1=>"hizumi",2=>"siblings",_=>"basile"};
                var actor=c.actors.FirstOrDefault(a=>a.Site==site&&a.Art.Sprite.Visible);
                if(actor!=null&&new Rect2(Vector2.Zero,c.GetViewportRect().Size).HasPoint(c.world.Transform*Head(actor))&&!main.Visible)
                    throw new Exception("Repère de quête principal manquant : "+site);
                if(main.Visible&&main.Text!=(c.phase==3||site=="basile"&&NativeProfile.Inventory.HasAlexPencil?"?":"!"))
                    throw new Exception("Repère de quête incorrect.");
            }
            if(c.phase==4&&main.Visible)throw new Exception("Repère de quête achevée persistant.");
            var view=new Vector2(1672,940);
            if(NativeUi.TryWorldMarkerBounds(Transform2D.Identity,new Vector2(-1,500),view,QuestUi.MarkerSize,12,out _)||
                !NativeUi.TryWorldMarkerBounds(Transform2D.Identity,new Vector2(800,500),view,QuestUi.MarkerSize,12,out var markerBox)||markerBox.Size!=QuestUi.MarkerSize)
                throw new Exception("Projection de repère commune invalide.");
            GD.Print("CAMP_SHARED_MARKERS_OK");
        }
        public override void _Draw(){
            if(c.stageTransition||c.traveling||c.arrivalInputLocked)return;
            if(!c.ConversationActive){
            NativeUi.DrawExplorationTitle(this,"Camp des fouilles");
            NativeUi.DrawVeilTimer(this,c.veil);
            if(c.dialog==""){
                var nearby=c.Nearby(interactionsOnly:true);
                var n=nearby??c.InteractiveAt(c.world.GetLocalMousePosition());
                if(n!=null&&!c.AutoPassage(n)){
                    var actor=c.actors.FirstOrDefault(a=>a.Site==n.Id&&a.Art.Sprite.Visible);
                    var anchor=c.pickups.TryGetValue(n.Id,out var pickup)?pickup.Sprite.Position+new Vector2(pickup.Sprite.Texture.GetWidth()*pickup.Sprite.Scale.X/2,0):
                        actor!=null?actor.Art.Sprite.Position+new Vector2(actor.Art.Sprite.Texture.GetWidth()*actor.Art.Sprite.Scale.X*.5f,-7):n.At-new Vector2(0,77);
                    var p=c.world.Transform*anchor;
                    var text=(n==nearby?GameControls.Label(GameControls.Use)+"  ·  ":"")+n.Name;
                    float width=Mathf.Max(160,c.font.GetStringSize(text,HorizontalAlignment.Left,-1,17).X+22);
                    float x=Mathf.Clamp(p.X-width/2,24,1648-width),y=Mathf.Clamp(p.Y-44,112,795);
                    if(n==nearby)NativeUi.DrawBubble(this,new Vector2((1672-width)/2,862),width,text);
                    else NativeUi.DrawBubble(this,new Vector2(x,y),width,text);
                }
            }
            }
            if(c.noticeImmediate&&c.noticeTime>0&&c.notebook.NotificationsAllowed)
                NativeUi.DrawBubble(this,NativeUi.ExplorationNotification.Position,NativeUi.ExplorationNotification.Size.X,c.notice);
            if(c.dialog==""||c.dialog=="pause")return;
            var pg=c.pages[c.page];
            Texture2D? portrait=null;
            if(pg.Portrait!=null && !portraits.TryGetValue(pg.Portrait,out portrait))
                portraits[pg.Portrait]=portrait=Tex(pg.Portrait);
            var nChars=NativeUi.VisibleCharacters(pg.Text,c.pageTime);
            NativeUi.DrawConversation(this,pg.Name,pg.Text[..nChars],
                nChars<pg.Text.Length?"Entrée / clic : afficher":c.ArrivalDialog?"Entrée / clic : continuer":"Entrée / clic : continuer   ·   Échap : fermer",portrait);
        }
    }
}
