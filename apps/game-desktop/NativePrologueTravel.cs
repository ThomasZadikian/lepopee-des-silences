using Godot;

// Reversible passages use the same persistent campaign, never a new run.
// Coordinates are authored walkable arrival anchors, not automatic triggers.
internal static class NativePrologueTravel
{
    internal static readonly Vector2 CampWest=new(208,864), CampTemple=new(1400,240),
        ClearingEast=new(1552,336), TempleEntrance=new(1200,1232),
        TempleGalleryReturn=new(1440,544), GalleryEntrance=new(1360,1264),
        GalleryLensReturn=new(1968,552), LentillesEntrance=new(2208,464), LentillesFolieReturn=new(528,1232), FolieEntrance=new(352,320), FolieReentry=new(544,640), FolieGrottoReturn=new(2208,976), GrottoEntrance=new(98,426), GrottoReentry=new(240,450), GrottoFernReturn=new(1320,395), FernArrival=new(245,545),FernCorridorReturn=new(1432,352),CorridorEntrance=new(264,956);

    internal static string ScenePath(string? scene)=>scene switch
    {
        "clearing"=>NativeProfile.ClearingScene,
        "temple"=>NativeProfile.TempleScene,
        "gallery"=>NativeProfile.GalleryScene,
        "lentilles"=>NativeProfile.LentillesScene,
        "folie"=>NativeProfile.FolieScene,
        "grotte"=>NativeProfile.GrottoScene,
        "faille"=>NativeProfile.FernScene,
        "corridor"=>NativeProfile.CorridorScene,
        "noooluth"=>NativeProfile.NoOoluthScene,
        _=>TempleAnnexLinks.Find(scene)?.ScenePath??NativeProfile.CampScene
    };

    internal static NativePrologueSave.Snapshot Destination(string scene,Vector2 position,int phase,int arrival)
    {
        var bag=NativeProfile.Inventory.Export();
        return new(NativePrologueSave.Version,scene,NativeProfile.Name,position.X,position.Y,false,phase,
            Observed:scene=="temple"&&bag.PriestessInscriptionRead,Open:scene=="temple",
            CampArrival:arrival,Bag:bag,TempleLayout:scene=="temple"?NativePrologueSave.AtriumLayout:scene=="gallery"?NativePrologueSave.GalleryLayout:scene=="lentilles"?NativePrologueSave.LentillesLayout:scene=="folie"?NativePrologueSave.FolieLayout:scene=="grotte"?NativePrologueSave.GrottoLayout:scene=="faille"?NativePrologueSave.FernLayout:scene=="corridor"?NativePrologueSave.CorridorLayout:TempleAnnexLinks.Find(scene)?.Layout??0,WorldTime:NativeProfile.WorldTime.Export());
    }

    internal static NativePrologueSave.Snapshot DestinationNoOoluth(Vector2 foot,int campArrival)=>new(
        NativePrologueSave.NoOoluthVersion,"noooluth",NativeProfile.Name,foot.X,foot.Y,false,4,
        CampArrival:campArrival,Bag:NativeProfile.Inventory.Export(),NoOoluth:NativeProfile.NoOoluth.Export());

    internal static bool CompletedCorridor(NativePrologueSave.Snapshot? checkpoint)=>
        checkpoint is {Scene:"corridor",Completed:true};

    // The title never guesses an arrival on a map that is not shipped. The
    // continuous terrain manifest provides the same safe foot as exploration.
    internal static bool TryNoOoluthArrival(out Vector2 arrival)
    {
        arrival=default;
        if(!ResourceLoader.Exists(NativeProfile.NoOoluthScene,"PackedScene")||!Godot.FileAccess.FileExists("res://assets/noooluth/world.json"))return false;
        try
        {
            var terrain=new NoOoluthRegionalClimate().Load("calm");
            arrival=terrain.Arrival;
            return float.IsFinite(arrival.X)&&float.IsFinite(arrival.Y)&&terrain.Can(arrival);
        }
        catch(Exception e){GD.PushWarning("Arrivée de No’Ooluth indisponible : "+e.Message);return false;}
    }
    internal static bool NoOoluthReady=>TryNoOoluthArrival(out _);
    internal static bool CanResume(NativePrologueSave.Snapshot? checkpoint,Lazy<bool>? forest=null)=>NativePrologueSave.Valid(checkpoint)&&
        (CompletedCorridor(checkpoint)||checkpoint!.Scene=="noooluth"?(forest?.Value??NoOoluthReady):ResourceLoader.Exists(ScenePath(checkpoint!.Scene),"PackedScene"));

    // Selection only; no file changes. The old completed corridor is still a
    // valid save. Its Bag is reused exactly, including identity and resources.
    internal static NativePrologueSave.Snapshot? ContinueCompletedCorridor(NativePrologueSave.Snapshot? checkpoint,Vector2 arrival)
    {
        if(!CompletedCorridor(checkpoint)||!NativePrologueSave.Valid(checkpoint)||!float.IsFinite(arrival.X)||!float.IsFinite(arrival.Y))return null;
        var forest=new NoOoluthProgress();
        var time=checkpoint!.WorldTime??WorldClock.Initial;
        forest.Time.Restore(time);
        var destination=checkpoint with{Version=NativePrologueSave.NoOoluthVersion,Scene="noooluth",X=arrival.X,Y=arrival.Y,Follow=false,Completed=false,TempleLayout=0,NoOoluth=forest.Export(),WorldTime=null};
        return NativePrologueSave.Valid(destination)?destination:null;
    }
    internal static NativePrologueSave.Snapshot? PrepareResume(NativePrologueSave.Snapshot? checkpoint)
    {
        if(!NativePrologueSave.Valid(checkpoint))return null;
        if(CompletedCorridor(checkpoint))return TryNoOoluthArrival(out var arrival)?ContinueCompletedCorridor(checkpoint,arrival):null;
        return CanResume(checkpoint)?checkpoint:null;
    }

    static string? justArrived;
    internal static string RoomName(string? scene)=>scene switch
    {
        "clearing"=>"La clairière","camp"=>"Camp des fouilles","temple"=>"Vestibule du temple",
        "gallery"=>"Galerie du temple","lentilles"=>"Chambre des lentilles","folie"=>"Chambre de la Folie",
        "grotte"=>"Cercle des canaux","faille"=>"Faille des fougères","corridor"=>"Corridor des racines","noooluth"=>"No’Ooluth",
        _=>TempleAnnexLinks.Find(scene)?.Title??"Le tome des silences"
    };

    internal static void Pass(SceneTree tree,NativePrologueSave.Snapshot destination,ExplorationPassageSequence.Walk? walk=null)
        =>PassCore(tree,destination,walk,animateArrival:true);

    // Combat is not a map passage. Resume the exact authoritative foot in
    // the checkpoint; no walking puppet, entry offset or held-key gate.
    internal static void ResumeEncounter(SceneTree tree,NativePrologueSave.Snapshot destination)
        =>PassCore(tree,destination,null,animateArrival:false);

    static void PassCore(SceneTree tree,NativePrologueSave.Snapshot destination,ExplorationPassageSequence.Walk? walk,bool animateArrival)
    {
        if(!NativePrologueSave.Valid(destination)||!ResourceLoader.Exists(ScenePath(destination.Scene)))
            throw new InvalidOperationException("Destination du prologue incompatible.");
        LoadScene(tree,ScenePath(destination.Scene),RoomName(destination.Scene),()=>
        {
            NativeProfile.Resume=destination;
            NativeProfile.ResumeCamp=false;
            NativeProfile.NewPrologue=false;
            NativeProfile.ArrivingFromClearing=false;
            if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(destination))
                GD.PushWarning("Impossible d’enregistrer le passage du prologue.");
            justArrived=animateArrival?destination.Scene:null;
        },walk,forceLoadInVerification:!animateArrival&&OS.GetCmdlineUserArgs().Contains("--ghost-quest-smoke"));
    }

    internal static async void LoadScene(SceneTree tree,string scenePath,string title,Action prepare,
        ExplorationPassageSequence.Walk? walk=null,bool forceLoadInVerification=false)
    {
        var source=tree.CurrentScene;
        try
        {
            // Legacy deterministic proofs exercise the identical threshold
            // and handoff without waiting for wall-clock choreography.
            if(NativePrologueSave.SuppressWrites&&!forceLoadInVerification&&!OS.GetCmdlineUserArgs().Contains("--passage-visual-smoke"))
            {
                prepare();
                if(tree.ChangeSceneToFile(scenePath)!=Error.Ok)throw new InvalidOperationException("Passage impossible.");
                return;
            }
            if(source!=null)source.ProcessMode=Node.ProcessModeEnum.Disabled;
            if(walk!=null)await ExplorationPassageSequence.Play(tree,walk,false);
            var loading=new PrologueLoadingVeil();
            tree.Root.AddChild(loading);loading.Build(title);
            // Give the renderer at least one full visible frame before any
            // resource request or PackedScene instantiation can block.
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            try
            {
                var request=ResourceLoader.LoadThreadedRequest(scenePath,"PackedScene",true);
                if(request!=Error.Ok)throw new InvalidOperationException("Chargement de la salle indisponible.");
                ResourceLoader.ThreadLoadStatus status;
                while((status=ResourceLoader.LoadThreadedGetStatus(scenePath))==ResourceLoader.ThreadLoadStatus.InProgress)
                    await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                if(status!=ResourceLoader.ThreadLoadStatus.Loaded||ResourceLoader.LoadThreadedGet(scenePath) is not PackedScene packed)
                    throw new InvalidOperationException("Ressource de salle indisponible.");
                List<Resource> warmed=[];
                try{warmed=await WarmMapTextures(tree,scenePath);}
                catch(Exception ex){GD.PushWarning("Préchauffage optionnel : "+ex.Message);}
                prepare();
                if(tree.ChangeSceneToPacked(packed)!=Error.Ok)throw new InvalidOperationException("Passage impossible.");
                await tree.ToSignal(tree,SceneTree.SignalName.SceneChanged);
                loading.SetProcessInput(false);loading.QueueFree();
                // Preserve ownership through _Ready so its ordinary GD.Load
                // reads the prepared cache instead of decoding again.
                GC.KeepAlive(warmed);
                GD.Print("PROLOGUE_PASSAGE_LOAD_OK : "+title);
            }
            catch(Exception e)
            {
                if(forceLoadInVerification)
                {
                    loading.SetProcessInput(false);loading.QueueFree();
                    GD.PushError("Retour de combat : "+e);tree.Quit(1);return;
                }
                GD.PushWarning("Passage : "+e.Message);
                loading.Error("Impossible de charger cette pièce.",()=>LoadScene(tree,scenePath,title,prepare,null));
            }
        }
        catch(Exception ex)
        {
            GD.PushError("Passage : "+ex);
            if(source!=null&&GodotObject.IsInstanceValid(source))source.ProcessMode=Node.ProcessModeEnum.Inherit;
            if(NativePrologueSave.SuppressWrites)tree.Quit(1);
        }
    }

    static IEnumerable<string> MapTexturePaths(string scenePath)
    {
        var map=scenePath switch{
            "res://Camp.tscn"=>"camp.json","res://TempleScene.tscn"=>"temple/atrium.json",
            "res://TempleGallery.tscn"=>"temple/gallery.json","res://TempleLentilles.tscn"=>"temple/lentilles.json",
            "res://TempleFolie.tscn"=>"temple/folie.json",_=>TempleAnnexLinks.FromPath(scenePath)?.MapPath};
        if(map!=null)
        {
            using var document=System.Text.Json.JsonDocument.Parse(Godot.FileAccess.GetFileAsString("res://assets/"+map));
            foreach(var texture in Inspect(document.RootElement))yield return texture;
        }
        foreach(var key in ExplorationCharsets.HeroKeys)yield return ExplorationCharsets.WalkPath(key);
        if(!PlayerPreferences.Current.Reduced&&scenePath is NativeProfile.CampScene or NativeProfile.ClearingScene or
            NativeProfile.GrottoScene or NativeProfile.FernScene or NativeProfile.CorridorScene)
            yield return "res://assets/ambiance/faune-aquarelle.webp";
        if(scenePath==NativeProfile.GrottoScene)
            foreach(var name in new[]{"architecture","vegetation","vegetation-rouge","porte","salamandre-petite"})
                yield return "res://assets/temple/grotte/"+name+".webp";
        if(scenePath==NativeProfile.FernScene)
        {
            yield return "res://assets/temple/faille/architecture.webp";
            yield return "res://assets/temple/grotte/vegetation.webp";
        }
        if(scenePath==NativeProfile.CorridorScene)
        {
            yield return "res://assets/temple/corridor/architecture.webp";
            yield return "res://assets/temple/corridor/fougere.webp";
        }
        if(scenePath==NativeProfile.ConclusionScene)yield return "res://assets/chapters/acte-ii.webp";
        static IEnumerable<string> Inspect(System.Text.Json.JsonElement element)
        {
            switch(element.ValueKind)
            {
                case System.Text.Json.JsonValueKind.String:
                    var value=element.GetString()!;
                    if(value.StartsWith("res://assets/")&&(value.EndsWith(".webp")||value.EndsWith(".png")||value.EndsWith(".svg")))yield return value;
                    break;
                case System.Text.Json.JsonValueKind.Object:
                    foreach(var property in element.EnumerateObject())foreach(var path in Inspect(property.Value))yield return path;
                    break;
                case System.Text.Json.JsonValueKind.Array:
                    foreach(var item in element.EnumerateArray())foreach(var path in Inspect(item))yield return path;
                    break;
            }
        }
    }

    static async Task<List<Resource>> WarmMapTextures(SceneTree tree,string scenePath)
    {
        var owned=new List<Resource>();
        // Limit concurrency while the outgoing map is retained in memory.
        // This is a cache warm-up, not a second source of map definitions.
        foreach(var batch in MapTexturePaths(scenePath).Distinct().Where(p=>ResourceLoader.Exists(p,"Texture2D")).Chunk(6))
        {
            var requested=batch.Where(p=>ResourceLoader.LoadThreadedRequest(p,"Texture2D")==Error.Ok).ToArray();
            while(requested.Any(p=>ResourceLoader.LoadThreadedGetStatus(p)==ResourceLoader.ThreadLoadStatus.InProgress))
                await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            foreach(var path in requested)
                if(ResourceLoader.LoadThreadedGetStatus(path)==ResourceLoader.ThreadLoadStatus.Loaded&&ResourceLoader.LoadThreadedGet(path) is Resource resource)owned.Add(resource);
        }
        GD.Print("PROLOGUE_PASSAGE_CACHE_OK : "+owned.Count+" textures préparées.");
        return owned;
    }

    // A cold resource proof uses the actual threaded passage cache, not a
    // separate loading mechanism or a profiling claim about the user’s PC.
    internal static async Task VerifyAmbientPrewarm(SceneTree tree)
    {
        const string atlas="res://assets/ambiance/faune-aquarelle.webp";
        bool reduced=PlayerPreferences.Current.Reduced;
        string[] rooms=[NativeProfile.CampScene,NativeProfile.ClearingScene,NativeProfile.GrottoScene,NativeProfile.FernScene,NativeProfile.CorridorScene];
        if(rooms.Any(room=>MapTexturePaths(room).Contains(atlas)==reduced)||
            MapTexturePaths(NativeProfile.FolieScene).Contains(atlas))
            throw new InvalidOperationException("La préparation de l’atlas doit suivre les cinq cartes vivantes et le mode réduit.");
        if(!reduced)
        {
            var cache=await WarmMapTextures(tree,NativeProfile.FernScene);
            if(!cache.OfType<Texture2D>().Any(t=>t.ResourcePath==atlas&&t.GetSize()==new Vector2(512,512)))
                throw new InvalidOperationException("L’atlas de faune n’a pas été préparé par le véritable cache de transition.");
        }
        GD.Print("AMBIENT_FAUNA_PREWARM_OK : cinq destinations, cache asynchrone réel, mode réduit.");
    }

    internal static async void Arrive(Node scene,string name,bool staged,ExplorationPassageSequence.Walk walk)
    {
        if(justArrived!=name)return;
        justArrived=null;
        if(staged||NativePrologueSave.SuppressWrites&&!OS.GetCmdlineUserArgs().Contains("--passage-visual-smoke"))return;
        // Never run an arrival sequence when resuming from the title, after
        // battle, or before an authored introductory scene.
        var tree=scene.GetTree();
        scene.ProcessMode=Node.ProcessModeEnum.Disabled;
        try
        {
            await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
            var start=ExplorationPassageSequence.Approach(walk.Grid,walk.To,walk.From);
            await ExplorationPassageSequence.Play(tree,walk with{From=start},true);
            // A key held through a loading screen must be released before
            // it can drive movement in the newly reached room.
            if(ExplorationMovement.Direction()!=Vector2.Zero)
            {
                var waiting=new CanvasLayer{Layer=91,ProcessMode=Node.ProcessModeEnum.Always};
                var label=new Label{Text="Relâchez la touche de déplacement pour reprendre",Position=new Vector2(420,820),
                    Size=new Vector2(832,42),HorizontalAlignment=HorizontalAlignment.Center,MouseFilter=Control.MouseFilterEnum.Ignore};
                label.AddThemeColorOverride("font_color",NativeUi.Gold);
                label.AddThemeColorOverride("font_outline_color",new Color("171421"));
                label.AddThemeConstantOverride("outline_size",7);label.AddThemeFontSizeOverride("font_size",22);
                tree.Root.AddChild(waiting);waiting.AddChild(label);
                try
                {
                    while(ExplorationMovement.Direction()!=Vector2.Zero)
                        await tree.ToSignal(tree,SceneTree.SignalName.ProcessFrame);
                }
                finally{waiting.QueueFree();}
            }
        }
        finally
        {
            if(GodotObject.IsInstanceValid(scene))scene.ProcessMode=Node.ProcessModeEnum.Inherit;
        }
    }

    // Exercised by desktop-flow-smoke across actual SceneTree replacements.
    const string StageKey="prologue_backtrack_stage", BagKey="prologue_backtrack_bag";
    internal static string Stage(SceneTree tree)=>tree.Root.HasMeta(StageKey)?tree.Root.GetMeta(StageKey).AsString():"";
    internal static void SetStage(SceneTree tree,string stage)=>tree.Root.SetMeta(StageKey,stage);
    internal static void BeginProof(SceneTree tree)
    {
        if(!NativeProfile.ArtsIntroduced)throw new InvalidOperationException("La leçon des Arts n’a pas été réellement suivie.");
        tree.Root.SetMeta(BagKey,System.Text.Json.JsonSerializer.Serialize(NativeProfile.Inventory.Export()));
        SetStage(tree,"camp-after-temple");
    }
    internal static void UpdateProofBag(SceneTree tree)=>tree.Root.SetMeta(BagKey,System.Text.Json.JsonSerializer.Serialize(NativeProfile.Inventory.Export()));
    internal static void VerifyBag(SceneTree tree)
    {
        var expected=System.Text.Json.JsonSerializer.Deserialize<NativePrologueInventory.Snapshot>(tree.Root.GetMeta(BagKey).AsString());
        // A genuine arrival may have registered the first visit to this
        // room; all other inventory state must still match exactly.
        var expectedBag=NativePrologueInventory.Restore(expected);
        var scene=tree.CurrentScene?.SceneFilePath;
        var room=NativePrologueInventory.TempleRoomKeys.FirstOrDefault(r=>ScenePath(r)==scene);
        if(room!=null)expectedBag.VisitTempleRoom(room);
        expected=expectedBag.Export();
        var current=NativeProfile.Inventory.Export();
        if(!CampDomainProof.EquivalentAfterWalking(expected,current)||NativeProfile.DisplayName!="Alix")
            throw new InvalidOperationException("L’aller-retour doit préserver l’inventaire, les découvertes, ressources et prénom.");
        tree.Root.SetMeta(BagKey,System.Text.Json.JsonSerializer.Serialize(current));
    }
    internal static void VerifyCheckpoint(NativePrologueSave.Snapshot checkpoint)
    {
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"iw-backtrack-{Guid.NewGuid():N}.json");
        try
        {
            if(!NativePrologueSave.Write(checkpoint,path))throw new InvalidOperationException("Sauvegarde aller-retour refusée.");
            var saved=NativePrologueSave.Read(path);
            if(saved is null||(saved with{Bag=null,NoOoluth=null})!=(checkpoint with{Bag=null,NoOoluth=null})||
                !NativePrologueInventory.Equivalent(saved.Bag,checkpoint.Bag)||!NoOoluthProgress.Equivalent(saved.NoOoluth,checkpoint.NoOoluth))
                throw new InvalidOperationException("Reprise d’une scène précédemment traversée invalide.");
        }
        finally{System.IO.File.Delete(path);}
    }
}
