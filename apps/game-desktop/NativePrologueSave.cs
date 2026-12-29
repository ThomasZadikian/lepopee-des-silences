using System.Text.Json;

internal static class NativePrologueSave
{
    internal sealed record Snapshot(int Version, string Scene, string? Name, float X, float Y,
        bool Follow, int Phase, bool Observed = false, bool Open = false, bool Completed = false, int CampArrival = 0, NativePrologueInventory.Snapshot? Bag = null, int TempleLayout = 0, NoOoluthProgress.Snapshot? NoOoluth = null, WorldClock.Snapshot? WorldTime = null);
    internal const int Version = 1; // historical prologue snapshots
    internal const int NoOoluthVersion=2; // older executables must refuse, never downgrade, forest progress
    internal const int AtriumLayout=1;
    internal const int GalleryLayout=2;
    internal const int LentillesLayout=3;
    internal const int FolieLayout=4;
    internal const int GrottoLayout=5;
    internal const int FernLayout=6;
    internal const int CorridorLayout=7;
    internal const float PrologueEndX=2928,PrologueEndY=682;
    const int MaxBytes = 65536;
    // Historical files are read-only import sources, never reused as live saves.
    internal static string LegacyPath=>Godot.ProjectSettings.GlobalizePath("user://prologue-v1.json");
    static NativeSaveArchive? archive;
    internal static NativeSaveArchive Archive=>archive??=new(Godot.ProjectSettings.GlobalizePath("user://saves"));
    internal static string PreCorridorPath=>System.IO.Path.Combine(Archive.DirectoryPath,"automatic-pre-corridor-v1.json");
    internal static string PreFernPath=>System.IO.Path.Combine(Archive.DirectoryPath,"automatic-pre-faille-v1.json");
    internal static NativeSaveArchive.ImportResult InitializeArchive()=>SuppressWrites?NativeSaveArchive.ImportResult.None:
        Archive.ImportLegacy(LegacyPath,NativeProfile.CampSavePath);

    // Count only time spent in the running traversal, not the title menu. Old
    // single-file saves had no elapsed time; preserve unknown instead of guessing.
    static readonly System.Diagnostics.Stopwatch clock=new();
    static long? basePlaySeconds;
    internal static long? PlaySeconds=>basePlaySeconds is {} initial
        ?initial+Math.Min((long)clock.Elapsed.TotalSeconds,long.MaxValue-initial):null;
    internal static void StartNewClock(){basePlaySeconds=0;clock.Restart();}
    internal static void ResumeClock(NativeSaveArchive.Entry entry){basePlaySeconds=entry.PlaySeconds;clock.Restart();}
    internal static void StopClock(){basePlaySeconds=null;clock.Reset();}
    internal static NativeSaveArchive.Entry? WriteManual(Snapshot snapshot,int? replaceId=null)
    {
        if(SuppressWrites||!Valid(snapshot))return null;
        if(replaceId is not {} id)return Archive.CreateManual(snapshot,PlaySeconds);
        return Archive.ReplaceManual(id,snapshot,PlaySeconds)?Archive.Manual(id).Entry:null;
    }

    internal static bool Valid(Snapshot? snapshot) =>
        snapshot is { Name.Length: <= 30, Phase: >= 0 and <= 4 }
        && snapshot.Version==(snapshot.Scene=="noooluth"?NoOoluthVersion:Version)
        && float.IsFinite(snapshot.X) && float.IsFinite(snapshot.Y) && NativePrologueInventory.Valid(snapshot.Bag)
        && (snapshot.WorldTime==null||snapshot.Scene!="noooluth"&&WorldClock.Valid(snapshot.WorldTime))
        && ((snapshot.Scene=="noooluth")== (snapshot.NoOoluth!=null))
        && (snapshot.Scene=="grotte"||snapshot.Bag?.Grotto?.Encounter!=GrottoProgress.EncounterState.Pending)
        && (snapshot.Bag?.AnnexEncounters??[]).All(r=>!AnnexEncounterLedger.Pending(r)||r.Key==snapshot.Scene)
        && (snapshot.Scene=="folie"||snapshot.Bag?.FolieEncounter is not { } meter||meter.Distance<meter.ThresholdSteps*FolieEncounterMeter.UnitsPerStep)
        && (snapshot.Scene switch
        {
            "camp" => snapshot.TempleLayout==0 && !snapshot.Observed && !snapshot.Open && !snapshot.Completed
                && snapshot.CampArrival is >= 0 and <= 2 && (snapshot.CampArrival != 1 || snapshot.Phase == 0),
            "clearing" => snapshot.TempleLayout==0 && !snapshot.Observed && !snapshot.Open && !snapshot.Completed
                && snapshot.Bag!=null && (snapshot.CampArrival is 0 or 2) && (snapshot.CampArrival==2||snapshot.Phase==0),
            "temple" => (snapshot.CampArrival is 0 or 2) && snapshot.Phase == 4 &&
                (snapshot.TempleLayout==0 && (!snapshot.Open||snapshot.Observed) && (!snapshot.Completed||snapshot.Open)
                    || snapshot.TempleLayout==AtriumLayout && snapshot.Open),
            "gallery" => snapshot.TempleLayout==GalleryLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag!=null&&!snapshot.Observed&&!snapshot.Open&&!snapshot.Completed,
            "lentilles" => snapshot.TempleLayout==LentillesLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag!=null&&!snapshot.Observed&&!snapshot.Open&&!snapshot.Completed,
            "folie" => snapshot.TempleLayout==FolieLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag is {ArtsIntroduced:true,LensRockMoved:true}&&!snapshot.Observed&&!snapshot.Open&&!snapshot.Completed,
            "grotte" => snapshot.TempleLayout==GrottoLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag is {ArtsIntroduced:true,LensRockMoved:true}&&!snapshot.Observed&&!snapshot.Open&&!snapshot.Completed,
            "faille" => snapshot.TempleLayout==FernLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag is {ArtsIntroduced:true,LensRockMoved:true,Grotto.AftermathComplete:true}&&!snapshot.Observed&&!snapshot.Open&&!snapshot.Completed,
            "corridor" => snapshot.TempleLayout==CorridorLayout&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)
                &&snapshot.Bag is {ArtsIntroduced:true,LensRockMoved:true,Grotto.AftermathComplete:true,FernIntroComplete:true}&&!snapshot.Observed&&!snapshot.Open
                &&(!snapshot.Completed||snapshot.X==PrologueEndX&&snapshot.Y==PrologueEndY),
            "noooluth" => snapshot.TempleLayout==0&&snapshot.Phase==4&&(snapshot.CampArrival is 0 or 2)&&
                snapshot.Bag is {ArtsIntroduced:true,LensRockMoved:true,Grotto.AftermathComplete:true,FernIntroComplete:true}&&
                !snapshot.Observed&&!snapshot.Open&&!snapshot.Completed&&!snapshot.Follow&&NoOoluthProgress.Valid(snapshot.NoOoluth),
            _ => TempleAnnexLinks.Find(snapshot.Scene) is {} annex&&TempleAnnexLinks.ValidSnapshot(snapshot,annex)
        });

    internal static Snapshot? Read(string? path = null)
    {
        if(path is null)return Archive.Automatic().Entry?.Snapshot;
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length is <= 0 or > MaxBytes) return null;
            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            var snapshot = JsonSerializer.Deserialize<Snapshot>(bytes);
            return Valid(snapshot) ? snapshot : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        { return null; }
    }

    internal static bool Write(Snapshot snapshot, string? path = null)
    {
        if (!Valid(snapshot)) return false;
        if(path is null)return SuppressWrites||Archive.WriteAutomatic(snapshot,PlaySeconds);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, snapshot);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
        finally
        {
            try { File.Delete(temporary); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static bool IsVerification => Godot.OS.GetCmdlineUserArgs().Any(arg =>
        arg.EndsWith("-smoke", StringComparison.Ordinal) || arg.StartsWith("--world-time=",StringComparison.Ordinal) || arg.StartsWith("--lentilles-",StringComparison.Ordinal) || arg.StartsWith("--folie-",StringComparison.Ordinal) || arg.StartsWith("--grotte-",StringComparison.Ordinal) || arg.StartsWith("--faille-",StringComparison.Ordinal) || arg.StartsWith("--corridor-",StringComparison.Ordinal) || arg.StartsWith("--noooluth-",StringComparison.Ordinal) || arg.StartsWith("--prologue-end-",StringComparison.Ordinal) || arg is "--map-audit" or "--smoke" or "--capture" or "--temple-capture" or "--temple-hearth-capture" or "--temple-companions-capture" or "--temple-loot-capture" or "--temple-arrival-preview" or "--gallery-capture" or "--gallery-preview" or "--gallery-arch-preview");

    internal static bool SuppressWrites => IsVerification || Godot.OS.GetCmdlineUserArgs().Any(arg =>
        arg.StartsWith("--camp-conversation-preview=",StringComparison.Ordinal) || arg is "--folie" or "--prologue-enemies-preview" or "--clearing-duel" or "--clearing-intro-preview" or "--clearing-intro-autoplay" or "--battle-autoplay" or "--camp-arrival-preview" or "--temple-layer-preview" or "--temple-priestess-preview");

    internal static void Smoke()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"infinite-way-save-{Guid.NewGuid():N}.json");
        try
        {
            var camp = new Snapshot(Version, "camp", "Thomas", 12, 34, true, 3);
            var temple = camp with { Scene = "temple", Phase = 4, Observed = true, Open = true };
            if (Read(path) is not null || !Write(camp, path) || Read(path) != camp
                || Write(temple with { Observed = false }, path) || Read(path) != camp
                || !Write(temple, path) || Read(path) != temple)
                throw new InvalidOperationException("Cycle de sauvegarde du prologue incorrect.");
            var atrium=temple with{Observed=false,TempleLayout=AtriumLayout};
            if(!Write(atrium,path)||Read(path)!=atrium||!Write(atrium with{Completed=true},path)||
                Write(atrium with{Open=false},path)||Write(atrium with{TempleLayout=2},path)||
                Write(camp with{TempleLayout=AtriumLayout},path))
                throw new InvalidOperationException("Sauvegarde du nouveau vestibule ouvert sans stèle incorrecte.");
            var gallery=camp with{Scene="gallery",Phase=4,Follow=false,CampArrival=2,TempleLayout=GalleryLayout,Bag=new NativePrologueInventory().Export(),X=480,Y=848};
            if(!Write(gallery,path)||Read(path) is not {Scene:"gallery",X:480,Y:848} galleryRead||
                !NativePrologueInventory.Equivalent(galleryRead.Bag,gallery.Bag)||Write(gallery with{Completed=true},path)||
                Write(gallery with{TempleLayout=0},path)||Write(gallery with{Phase=3},path))
                throw new InvalidOperationException("Sauvegarde indépendante de la galerie invalide.");
            var pending=camp with { Phase=0, CampArrival=1 };
            var briefed=pending with { CampArrival=2 };
            if(!Write(pending,path)||Read(path)!=pending||Write(pending with { Phase=1 },path)||
                !Write(briefed,path)||Read(path)!=briefed||Write(briefed with { CampArrival=3 },path))
                throw new InvalidOperationException("État du tutoriel d’arrivée non sauvegardé correctement.");
            var clearing=camp with { Scene="clearing", CampArrival=2, Bag=new NativePrologueInventory().Export(), Follow=false };
            if(!Write(clearing,path)||Read(path) is not {Scene:"clearing",Phase:3,CampArrival:2} reloaded||
                !NativePrologueInventory.Equivalent(reloaded.Bag,clearing.Bag)||
                Write(clearing with{Bag=null},path)||Write(clearing with{CampArrival=1},path)||
                Write(clearing with{CampArrival=0},path)||!Write(clearing with{CampArrival=0,Phase=0},path))
                throw new InvalidOperationException("Reprise de la clairière avant ou après le Camp incompatible.");
            File.WriteAllText(path, "{\"Version\":1,\"Scene\":\"camp\",\"Name\":\"Thomas\",\"X\":12,\"Y\":34,\"Follow\":true,\"Phase\":3}");
            if(Read(path)!=camp)throw new InvalidOperationException("Les anciennes sauvegardes doivent rester compatibles.");
            var fernBag=new NativePrologueInventory();
            fernBag.IntroduceArtsFromStory();fernBag.ObserveLensRock();fernBag.MoveLensRock();
            fernBag.Grotto.Present();fernBag.Grotto.Begin();fernBag.Grotto.Complete();fernBag.Grotto.FinishAftermath();
            var beforeFern=camp with{Scene="grotte",Phase=4,Follow=false,CampArrival=2,TempleLayout=GrottoLayout,Bag=fernBag.Export(),X=1320,Y=395};
            var oldShape=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(beforeFern))!;
            oldShape["Bag"]!.AsObject().Remove("FernIntroComplete");
            File.WriteAllText(path,oldShape.ToJsonString());
            var oldCheckpoint=Read(path);
            if(oldCheckpoint is not {Scene:"grotte",Bag.FernIntroComplete:false}||
                !NativePrologueInventory.Equivalent(oldCheckpoint.Bag,beforeFern.Bag))
                throw new InvalidOperationException("Ancienne sauvegarde Grotte non reprise.");
            var pendingFern=beforeFern with{Scene="faille",TempleLayout=FernLayout,X=245,Y=545};
            if(!Write(pendingFern,path)||Read(path) is not {Scene:"faille",Bag.FernIntroComplete:false})
                throw new InvalidOperationException("Reprise avant scène Faille invalide.");
            fernBag.CompleteFernIntro();
            var completedFern=pendingFern with{Bag=fernBag.Export(),X=272,Y=544};
            if(!Write(completedFern,path)||Read(path) is not {Scene:"faille",Bag.FernIntroComplete:true}||
                Write(completedFern with{Bag=completedFern.Bag! with{Grotto=completedFern.Bag.Grotto! with{AftermathComplete=false}}},path))
                throw new InvalidOperationException("Etat durable de l’éboulement invalide.");
            Godot.GD.Print("FERN_SAVE_COMPAT_OK : ancienne Grotte, scène en attente, scène achevée.");
            var corridor=completedFern with{Scene="corridor",TempleLayout=CorridorLayout,X=264,Y=956};
            if(!Write(corridor,path)||Read(path) is not {Scene:"corridor",Bag.FernIntroComplete:true}||
                Write(corridor with{Bag=pendingFern.Bag},path))
                throw new InvalidOperationException("Le corridor exige la scène de la Faille achevée et doit être repris.");
            Godot.GD.Print("CORRIDOR_SAVE_OK");
            var finale=corridor with{X=2928,Y=682,Completed=true};
            if(!Write(finale,path)||Read(path) is not {Scene:"corridor",Completed:true,X:2928,Y:682} finished
                ||!NativePrologueInventory.Equivalent(finale.Bag,finished.Bag)
                ||Write(finale with{X=264,Y=956},path)||Write(finale with{Bag=pendingFern.Bag},path))
                throw new InvalidOperationException("La fin du prologue doit être persistée uniquement au véritable seuil final.");
            Godot.GD.Print("PROLOGUE_END_SAVE_OK");

            File.WriteAllText(path, "{\"Version\":99}");
            if (Read(path) is not null) throw new InvalidOperationException("Version de sauvegarde inconnue acceptée.");
            Godot.GD.Print("PROLOGUE_SAVE_OK");
        }
        finally { File.Delete(path); }
    }
}
