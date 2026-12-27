// Real gameplay snapshots (not a second simulation) in a disposable directory.
// This proof is deliberately independent of user:// and never touches player data.
internal static class NativeSaveArchiveProof
{
    static void Require(bool condition,string why)
    {if(!condition)throw new InvalidOperationException("Archives de sauvegarde : "+why);}
    static bool Equivalent(NativePrologueSave.Snapshot left,NativePrologueSave.Snapshot right)=>
        (left with{Bag=null,NoOoluth=null})==(right with{Bag=null,NoOoluth=null})&&NativePrologueInventory.Equivalent(left.Bag,right.Bag)&&NoOoluthProgress.Equivalent(left.NoOoluth,right.NoOoluth);
    internal static void Verify()
    {
        var root=Path.Combine(Path.GetTempPath(),"iw-archive-proof-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var legacy=Path.Combine(root,"prologue-v1.json");
            var legacyCamp=Path.Combine(root,"camp-v1.json");
            var directory=Path.Combine(root,"archive");
            DateTimeOffset stamp=new(2026,1,1,12,0,0,TimeSpan.Zero);
            var store=new NativeSaveArchive(directory,()=>stamp);
            var camp=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp","Alix",208,864,false,3,
                CampArrival:2,Bag:new NativePrologueInventory().Export());
            var bag=new NativePrologueInventory();bag.IntroduceArtsFromStory();bag.ObserveLensRock();bag.MoveLensRock();
            bag.MarkTemplePresented();bag.Collect(NativePrologueInventory.PencilSite);bag.ReturnAlexPencil();
            bag.RecordCompanionConversation(NativeCompanionNotes.HearthSource);bag.MarkCompanionsTutorialSeen();
            bag.Collect(NativePrologueInventory.FolieKeySite);bag.FolieEncounters.MarkPresented();bag.FolieEncounters.ObserveMovement(42);
            bag.Grotto.Present();bag.Grotto.ObserveRunes();bag.AnalyzeGrottoRunes();bag.Grotto.Begin();bag.Grotto.Complete();bag.Grotto.FinishAftermath();bag.CompleteFernIntro();
            bag.ObserveFernRune();bag.ObserveFernPlant();bag.OpenFernChest();bag.EquipFernRing("mina");bag.TrySpendVeilPoint();bag.RememberAnalyzedEnemy("enemy.veilleur");
            Require(bag.HasOldRing&&bag.FernRingOwner=="mina"&&bag.AlexPencilReturned&&bag.CompanionsTutorialSeen,"fixture d’inventaire et de progression réels");
            var finale=camp with{Scene="corridor",X=NativePrologueSave.PrologueEndX,Y=NativePrologueSave.PrologueEndY,
                Phase=4,Completed=true,TempleLayout=NativePrologueSave.CorridorLayout,Bag=bag.Export()};
            Require(store.Latest() is null&&store.Manuals().Count==0&&store.Automatic().Status==NativeSaveArchive.Status.Empty,"archive initiale vide");
            Require(NativePrologueSave.Write(finale,legacy),"source réelle avec fin du prologue");
            File.SetLastWriteTimeUtc(legacy,stamp.AddDays(-1).UtcDateTime);
            var original=File.ReadAllBytes(legacy);
            Require(store.ImportLegacy(legacy,legacyCamp)==NativeSaveArchive.ImportResult.Imported&&
                store.ImportLegacy(legacy,legacyCamp)==NativeSaveArchive.ImportResult.AlreadyDone,"migration une seule fois");
            Require(store.Manual(1).Entry is {PlaySeconds:null,Snapshot.Completed:true} imported&&Equivalent(imported.Snapshot,finale)&&
                File.ReadAllBytes(legacy).SequenceEqual(original),"reprise de l’ancienne partie sans édition de la source ni temps inventé");
            // Old progress remains selectable even if a new game writes autosave.
            Require(store.WriteAutomatic(camp,10)&&store.Automatic().Entry is {PlaySeconds:10,Snapshot.Name:"Alix"},"auto indépendante");
            stamp=stamp.AddMinutes(1);
            var manual=store.CreateManual(camp,31);
            Require(manual is {Id:2,PlaySeconds:31}&&store.Manuals().Count==2,"nouvelle sauvegarde libre");
            stamp=stamp.AddMinutes(1);
            var other=camp with{Name="Bérénice",X=320,Y=450};
            var second=store.CreateManual(other,62);
            Require(second is {Id:3,PlaySeconds:62}&&store.Manuals().Select(x=>x.Id).SequenceEqual([3,2,1])&&store.Latest() is {Kind:NativeSaveArchive.Kind.Manual,Id:3},"tri des manuelles récentes et identités distinctes");
            stamp=stamp.AddMinutes(1);
            var moved=camp with{X=400,Y=500};
            Require(store.WriteAutomatic(moved,90)&&Equivalent(store.Automatic().Entry!.Snapshot,moved)&&store.Latest() is {Kind:NativeSaveArchive.Kind.Automatic}&&
                Equivalent(store.Manual(2).Entry!.Snapshot,camp)&&Equivalent(store.Manual(3).Entry!.Snapshot,other)&&
                Equivalent(store.Manual(1).Entry!.Snapshot,finale),"l’auto n’écrase aucune progression manuelle");
            Require(!store.WriteAutomatic(moved with{X=float.NaN})&&Equivalent(store.Automatic().Entry!.Snapshot,moved),"rejet d’un snapshot invalide sans perte");
            stamp=stamp.AddMinutes(1);
            Require(store.ReplaceManual(2,moved,91)&&!store.ReplaceManual(99,camp)&&
                store.Manual(2).Entry is {Revision:2,PlaySeconds:91}&&Equivalent(store.Manual(3).Entry!.Snapshot,other),"remplacement explicite isolé");
            var manualPath=store.FilePath(2,NativeSaveArchive.Kind.Manual);
            File.WriteAllText(manualPath,"{octets interrompus");
            Require(store.Manual(2) is {Status:NativeSaveArchive.Status.Recovered,Entry:{} recovered}&&Equivalent(recovered.Snapshot,camp),"relecture de la dernière copie manuelle valide");
            Require(store.ReplaceManual(2,moved,92)&&Equivalent(store.Manual(2).Entry!.Snapshot,moved),"nouvelle écriture après récupération");
            File.WriteAllText(manualPath,"{Version:999}");
            Require(Equivalent(store.Manual(2).Entry!.Snapshot,camp),"une primaire corrompue ne contamine pas sa copie valide");
            File.WriteAllText(manualPath,"{\"Version\":999}");
            Require(store.Manual(2).Status==NativeSaveArchive.Status.Unreadable&&!store.ReplaceManual(2,moved),"aucune rétrogradation silencieuse d’un format futur");
            var autoPath=store.FilePath(0,NativeSaveArchive.Kind.Automatic);
            File.WriteAllText(autoPath,"invalide");
            Require(store.Automatic() is {Status:NativeSaveArchive.Status.Recovered,Entry:{} autoBackup}&&Equivalent(autoBackup.Snapshot,camp),"récupération auto indépendante");
            File.WriteAllText(autoPath+".bak","invalide");
            Require(store.Automatic().Status==NativeSaveArchive.Status.Unreadable&&!store.WriteAutomatic(camp)&&File.ReadAllText(autoPath)=="invalide","archives illisibles non écrasées");
            Require(store.Manual(3).Entry is not null,"la corruption de l’auto n’empêche pas les manuelles");
            byte[] corrupt=File.ReadAllBytes(autoPath),corruptBackup=File.ReadAllBytes(autoPath+".bak");
            Require(store.ShelterUnreadableAutomatic()&&store.Automatic().Status==NativeSaveArchive.Status.Empty,"mise à l’abri explicite de l’auto illisible");
            var sheltered=Directory.GetDirectories(Path.Combine(directory,"recovery")).Single();
            Require(File.ReadAllBytes(Path.Combine(sheltered,"automatic.json")).SequenceEqual(corrupt)&&
                File.ReadAllBytes(Path.Combine(sheltered,"automatic.json.bak")).SequenceEqual(corruptBackup)&&
                store.WriteAutomatic(camp)&&!store.ShelterUnreadableAutomatic()&&Equivalent(store.Manual(3).Entry!.Snapshot,other),"octets originaux conservés, reprise d’une nouvelle auto, refus de déplacer l’auto lisible");
            // Inject a failed backup write without relying on process UID or ACL.
            string blocked=store.FilePath(3,NativeSaveArchive.Kind.Manual)+".bak";
            Directory.CreateDirectory(blocked);
            Require(!store.ReplaceManual(3,moved)&&Equivalent(store.Manual(3).Entry!.Snapshot,other),"échec d’écriture sans perte de la primaire");
            Require(!Directory.EnumerateFiles(directory,"*.tmp").Any(),"suppression des fichiers temporaires après échec");
            // A partial shelter cannot clear the automatic slot if a path is
            // obstructed. The successfully moved primary must come back intact.
            var interrupted=new NativeSaveArchive(Path.Combine(root,"interrupted-shelter"));
            string blockedAuto=interrupted.FilePath(0,NativeSaveArchive.Kind.Automatic);
            Directory.CreateDirectory(blockedAuto+".bak");File.WriteAllText(blockedAuto,"corrupt primary");
            Require(!interrupted.ShelterUnreadableAutomatic()&&File.ReadAllText(blockedAuto)=="corrupt primary"&&Directory.Exists(blockedAuto+".bak"),"retour en arrière après mise à l’abri partielle");
            // Cross-file copy is not mistaken for another record.
            File.Copy(store.FilePath(3,NativeSaveArchive.Kind.Manual),store.FilePath(4,NativeSaveArchive.Kind.Manual));
            Require(store.Manual(4).Status==NativeSaveArchive.Status.Unreadable,"identité de sauvegarde validée");
            // Legacy Camp can still be imported if it is the only historical data.
            string missing=Path.Combine(root,"absent.json");
            File.WriteAllText(legacyCamp,"{\"Version\":1,\"X\":12,\"Y\":34,\"Phase\":2,\"Follow\":true,\"GivenName\":\"Ariane\"}");
            var oldCamp=new NativeSaveArchive(Path.Combine(root,"old-camp"));
            Require(oldCamp.ImportLegacy(missing,legacyCamp)==NativeSaveArchive.ImportResult.Imported&&
                oldCamp.Manual(1).Entry is {PlaySeconds:null,Snapshot.Scene:"camp",Snapshot.Name:"Ariane",Snapshot.Phase:2,Snapshot.X:12},"ancien Camp conservé");
            File.WriteAllText(legacy,"{\"Version\":99}");
            var unknown=new NativeSaveArchive(Path.Combine(root,"unknown"));
            Require(unknown.ImportLegacy(legacy,legacyCamp)==NativeSaveArchive.ImportResult.Unreadable&&unknown.Latest() is null,"ne pas remplacer une ancienne progression inconnue par un Camp antérieur");
            Godot.GD.Print("NATIVE_SAVE_ARCHIVE_OK : migration, manuelles libres, auto séparée, dates, validation, copie de secours et échec d’écriture vérifiés.");
        }
        finally{Directory.Delete(root,true);}
    }
}
