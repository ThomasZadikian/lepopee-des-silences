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
        _=>NativeProfile.CampScene
    };

    internal static NativePrologueSave.Snapshot Destination(string scene,Vector2 position,int phase,int arrival)
    {
        var bag=NativeProfile.Inventory.Export();
        return new(NativePrologueSave.Version,scene,NativeProfile.Name,position.X,position.Y,false,phase,
            Observed:scene=="temple"&&bag.PriestessInscriptionRead,Open:scene=="temple",
            CampArrival:arrival,Bag:bag,TempleLayout:scene=="temple"?NativePrologueSave.AtriumLayout:scene=="gallery"?NativePrologueSave.GalleryLayout:scene=="lentilles"?NativePrologueSave.LentillesLayout:scene=="folie"?NativePrologueSave.FolieLayout:scene=="grotte"?NativePrologueSave.GrottoLayout:scene=="faille"?NativePrologueSave.FernLayout:scene=="corridor"?NativePrologueSave.CorridorLayout:0);
    }

    internal static void Pass(SceneTree tree,NativePrologueSave.Snapshot destination)
    {
        if(!NativePrologueSave.Valid(destination)||!ResourceLoader.Exists(ScenePath(destination.Scene)))
            throw new InvalidOperationException("Destination du prologue incompatible.");
        NativeProfile.Resume=destination;
        NativeProfile.ResumeCamp=false;
        NativeProfile.NewPrologue=false;
        NativeProfile.ArrivingFromClearing=false;
        if(!NativePrologueSave.SuppressWrites&&!NativePrologueSave.Write(destination))
            GD.PushWarning("Impossible d’enregistrer le passage du prologue.");
        var error=tree.ChangeSceneToFile(ScenePath(destination.Scene));
        if(error!=Error.Ok){NativeProfile.Resume=null;throw new InvalidOperationException($"Passage impossible : {error}");}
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
        if(!NativePrologueInventory.Equivalent(expected,NativeProfile.Inventory.Export())||NativeProfile.DisplayName!="Alix")
            throw new InvalidOperationException("L’aller-retour doit préserver l’inventaire, les découvertes, ressources et prénom.");
    }
    internal static void VerifyCheckpoint(NativePrologueSave.Snapshot checkpoint)
    {
        var path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),$"iw-backtrack-{Guid.NewGuid():N}.json");
        try
        {
            if(!NativePrologueSave.Write(checkpoint,path))throw new InvalidOperationException("Sauvegarde aller-retour refusée.");
            var saved=NativePrologueSave.Read(path);
            if(saved is null||(saved with{Bag=null})!=(checkpoint with{Bag=null})||
                !NativePrologueInventory.Equivalent(saved.Bag,checkpoint.Bag))
                throw new InvalidOperationException("Reprise d’une scène précédemment traversée invalide.");
        }
        finally{System.IO.File.Delete(path);}
    }
}
