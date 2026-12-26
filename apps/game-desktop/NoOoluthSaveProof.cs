using Godot;

// Persistence proof uses real inventory events and the actual native archive.
// A completed corridor from the previous release is still a valid record.
internal static class NoOoluthSaveProof
{
    static void Require(bool condition,string why)
    {if(!condition)throw new InvalidOperationException("Sauvegarde de No’Ooluth : "+why);}
    internal static NativePrologueSave.Snapshot CompletedFixture()
    {
        var bag=new NativePrologueInventory();bag.IntroduceArtsFromStory();bag.ObserveLensRock();bag.MoveLensRock();
        bag.MarkTemplePresented();bag.Collect(NativePrologueInventory.PencilSite);bag.ReturnAlexPencil();
        bag.RecordCompanionConversation(NativeCompanionNotes.HearthSource);bag.MarkCompanionsTutorialSeen();
        bag.Collect(NativePrologueInventory.FolieKeySite);bag.FolieEncounters.MarkPresented();bag.FolieEncounters.ObserveMovement(42);
        bag.Grotto.Present();bag.Grotto.ObserveRunes();bag.AnalyzeGrottoRunes();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();bag.CompleteFernIntro();
        bag.ObserveFernRune();bag.ObserveFernPlant();bag.OpenFernChest();bag.EquipFernRing("mina");bag.TrySpendVeilPoint();bag.RememberAnalyzedEnemy("enemy.veilleur");
        Require(bag.HasOldRing&&bag.FernRingOwner=="mina"&&bag.AlexPencilReturned&&bag.CompanionsTutorialSeen,"équipement, reçu et carnet réels dans le point final");
        return new(NativePrologueSave.Version,"corridor","Alix",NativePrologueSave.PrologueEndX,NativePrologueSave.PrologueEndY,false,4,
            Completed:true,CampArrival:2,Bag:bag.Export(),TempleLayout:NativePrologueSave.CorridorLayout);
    }
    internal static void Verify()
    {
        var completed=CompletedFixture();
        Require(NativePrologueSave.Valid(completed)&&completed.NoOoluth==null,"les anciens checkpoints terminés restent valides");
        int checks=0;
        var available=new Lazy<bool>(()=>{checks++;return true;});
        Require(!NativePrologueTravel.CanResume(null,available)&&checks==0&&
            NativePrologueTravel.CanResume(completed,available)&&NativePrologueTravel.CanResume(completed,available)&&checks==1&&
            !NativePrologueTravel.CanResume(completed with{Version=999},available),"une lecture par liste, validation individuelle");
        var arrival=new Vector2(600,3500); // isolated data fixture; title migration uses the actual terrain
        var start=NativePrologueTravel.ContinueCompletedCorridor(completed,arrival);
        Require(start is {Version:NativePrologueSave.NoOoluthVersion,Scene:"noooluth",Completed:false,NoOoluth.RegionId:"canopy",NoOoluth.Layer:"ground",Name:"Alix",Phase:4,CampArrival:2}&&
            start!.X==arrival.X&&start.Y==arrival.Y&&NativePrologueInventory.Equivalent(start.Bag,completed.Bag),"conversion sans pertes à l’arrivée");
        Require(NativePrologueTravel.ContinueCompletedCorridor(completed with{Completed=false},arrival)==null&&
            NativePrologueTravel.ContinueCompletedCorridor(completed,new(float.NaN,0))==null,"aucune conversion d’une conclusion non achevée ou d’un point invalide");
        Require(completed.Completed&&completed.Scene=="corridor"&&completed.NoOoluth==null,"le document d’origine n’est pas transformé");
        var knowledge=NoOoluthProgress.Restore(start!.NoOoluth);
        Require(knowledge.DiscoveredRegions.SequenceEqual(["canopy"])&&knowledge.ExploredCells.Count==0&&knowledge.Events.Count==0,"aucune région, cellule ou quête inventée à l’arrivée");
        knowledge.EnterRegion("marsh","upper");knowledge.RevealCells([0,41,3071,41]);knowledge.EnterRegion("roots","ground");knowledge.RevealCells([1220]);
        Require(knowledge.DiscoveredRegions.ToHashSet().SetEquals(["canopy","marsh","roots"])&&knowledge.ExploredCells.ToHashSet().SetEquals([0,41,1220,3071]),"discovery stable malgré le passage entre régions et hauteurs");
        knowledge.SetClimate("frost");knowledge.RememberClimateFacts(["marsh-2-frost-ice-flowers"],["marsh-2-ice"]);
        Require(!knowledge.OpeningComplete&&!knowledge.HizumiMissing,"l’enlèvement ne doit pas précéder la scène");
        Require(knowledge.FinishOpening()&&!knowledge.FinishOpening(),"événement unique");
        var exported=knowledge.Export();
        Require(exported.OpeningComplete&&exported.HizumiMissing&&NoOoluthProgress.Restore(exported).HizumiMissing,
            "absence d’Hizumi persistante");
        Require(!NoOoluthProgress.Valid(exported with{OpeningComplete=false}),"absence non introduite refusée");
        Require(exported.Climate=="frost"&&NoOoluthProgress.Equivalent(exported,NoOoluthProgress.Restore(exported).Export()),"climat et découvertes restaurés");
        var v2=exported with{Version=2,Climate=null,ClimateDiscoveries=null,KnownClimateRoutes=null,OpeningComplete=false,HizumiMissing=false};
        Require(NoOoluthProgress.Restore(v2).Climate=="calm"&&NoOoluthProgress.Valid(v2),"ancienne sauvegarde migrée en accalmie");
        var withEvents=exported with{Events=[new("test-event",NoOoluthProgress.EventScope.Local,2,false),new("test-event",NoOoluthProgress.EventScope.Regional,3,true)]};
        Require(NoOoluthProgress.Valid(exported)&&NoOoluthProgress.Valid(withEvents)&&NoOoluthProgress.Equivalent(withEvents,NoOoluthProgress.Restore(withEvents).Export()),"contrat d’événements distinct sans contenu instancié");
        Require(!NoOoluthProgress.Valid(exported with{Version=99})&&!NoOoluthProgress.Valid(exported with{Layer="unknown"})&&
            !NoOoluthProgress.Valid(exported with{RegionId="unknown"})&&!NoOoluthProgress.Valid(exported with{DiscoveredRegions=["marsh","roots"]})&&
            !NoOoluthProgress.Valid(exported with{DiscoveredRegions=["canopy","roots","roots"]})&&
            !NoOoluthProgress.Valid(exported with{ExploredCells=[-1]})&&!NoOoluthProgress.Valid(exported with{ExploredCells=[3072]})&&
            !NoOoluthProgress.Valid(exported with{ExploredCells=[10,10]})&&!NoOoluthProgress.Valid(withEvents with{Events=[withEvents.Events![0],withEvents.Events[0]]}),"états invalides refusés");
        Require(NoOoluthProgress.Valid(exported with{ExploredCells=null,Events=null})&&NoOoluthProgress.Restore(exported with{ExploredCells=null}).ExploredCells.Count==0,"ancienne forme de brouillard non inventée");
        var oldPrototype=withEvents with{Version=1};
        var migrated=NoOoluthProgress.Restore(oldPrototype).Export();
        Require(NoOoluthProgress.Valid(oldPrototype)&&migrated.Version==NoOoluthProgress.Version&&
                NoOoluthProgress.Equivalent(withEvents,migrated),"Migration du sous-état de carte v1 sans perte de connaissance ni d’événement.");
        var forest=start with{X=1100,Y=2400,NoOoluth=withEvents};
        Require(NativePrologueSave.Valid(forest)&&!NativePrologueSave.Valid(forest with{Version=NativePrologueSave.Version})&&
            !NativePrologueSave.Valid(completed with{Version=NativePrologueSave.NoOoluthVersion})&&!NativePrologueSave.Valid(forest with{Completed=true})&&
            !NativePrologueSave.Valid(forest with{Bag=null})&&!NativePrologueSave.Valid(forest with{NoOoluth=null})&&
            !NativePrologueSave.Valid(completed with{NoOoluth=withEvents}),"contrat de chapitre fermé et bag obligatoire");
        string root=Path.Combine(Path.GetTempPath(),"iw-noooluth-save-proof-"+Guid.NewGuid().ToString("N"));
        try
        {
            var archive=new NativeSaveArchive(root);
            Require(archive.WriteAutomatic(completed,7200)&&archive.CreateManual(completed,7200)!=null,"archives anciennes encore écrivables/lisibles");
            byte[] original=File.ReadAllBytes(archive.FilePath(1,NativeSaveArchive.Kind.Manual));
            Require(archive.WriteAutomatic(forest,7230)&&archive.CreateManual(forest,7230)!=null,"sauvegarde auto et manuelle depuis la forêt");
            var auto=archive.Automatic().Entry;
            var manual=archive.Manual(2).Entry;
            Require(auto is {PlaySeconds:7230}&&manual is {PlaySeconds:7230}&&
                Equivalent(forest,auto.Snapshot)&&Equivalent(forest,manual.Snapshot)&&
                File.ReadAllBytes(archive.FilePath(1,NativeSaveArchive.Kind.Manual)).SequenceEqual(original),"position, étage, carte, événements, ressources et source ancienne conservés");
            var legacyJson="{\"Version\":1,\"Scene\":\"camp\",\"Name\":\"Alix\",\"X\":208,\"Y\":864,\"Follow\":false,\"Phase\":0}";
            string legacyFile=Path.Combine(root,"v1.json");File.WriteAllText(legacyFile,legacyJson);
            Require(NativePrologueSave.Read(legacyFile) is {Scene:"camp",NoOoluth:null},"lecture des v1 sans champ forêt");
            NativePrologueTravel.VerifyCheckpoint(forest);
            Require(archive.WriteAutomatic(forest with{X=1200},7260),"copie de secours de la forêt");
            string newerPath=archive.FilePath(0,NativeSaveArchive.Kind.Automatic);
            var newer=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(newerPath))!;
            newer["Snapshot"]!["NoOoluth"]!["Version"]=99;File.WriteAllText(newerPath,newer.ToJsonString());
            byte[] newerBytes=File.ReadAllBytes(newerPath);
            Require(archive.Automatic().Status==NativeSaveArchive.Status.Unreadable&&!archive.WriteAutomatic(forest)&&
                File.ReadAllBytes(newerPath).SequenceEqual(newerBytes),"une version future du sous-état ne se rétrograde pas via son backup");
        }
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        GD.Print("NOOOLUTH_SAVE_OK : ancienne conclusion, ressources, hauteur, régions, brouillard, états distincts et archives indépendantes.");
    }
    static bool Equivalent(NativePrologueSave.Snapshot a,NativePrologueSave.Snapshot b)=>
        (a with{Bag=null,NoOoluth=null})==(b with{Bag=null,NoOoluth=null})&&
        NativePrologueInventory.Equivalent(a.Bag,b.Bag)&&NoOoluthProgress.Equivalent(a.NoOoluth,b.NoOoluth);
}
