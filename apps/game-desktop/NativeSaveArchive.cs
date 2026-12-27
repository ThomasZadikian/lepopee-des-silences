using System.Text.Json;
using System.Text.Json.Serialization;

// Storage only. Manual save selection and navigation belong to the client;
// the original Snapshot remains the one authority on gameplay state.
internal sealed class NativeSaveArchive(string directory,Func<DateTimeOffset>? now=null)
{
    internal enum Kind { Automatic, Manual }
    internal enum Status { Empty, Available, Recovered, Unreadable }
    internal enum ImportResult { None, Imported, AlreadyDone, Unreadable, Failed }
    internal sealed record Entry(int Version, int Id, Kind Kind, long Revision,
        DateTimeOffset SavedAt, long? PlaySeconds, NativePrologueSave.Snapshot Snapshot);
    internal sealed record ReadResult(Status Status, Entry? Entry)
    {
        internal bool Occupied=>Status!=NativeSaveArchive.Status.Empty;
    }
    const int Version=1;
    const int MaxBytes=131072;
    const string ImportMarker="legacy-import-v1.done";
    static readonly JsonSerializerOptions Options=new(){Converters={new JsonStringEnumConverter(allowIntegerValues:false)}};
    readonly object gate=new();
    DateTimeOffset Now()=>now?.Invoke()??DateTimeOffset.UtcNow;
    internal string DirectoryPath=>directory;

    internal string FilePath(int id,Kind kind)
    {
        if(kind==Kind.Automatic&&id==0)return System.IO.Path.Combine(directory,"automatic.json");
        if(kind!=Kind.Manual||id<1)throw new ArgumentOutOfRangeException();
        return System.IO.Path.Combine(directory,$"manual-{id:D8}.json");
    }

    internal ReadResult Automatic()=>Read(0,Kind.Automatic);
    internal ReadResult Manual(int id)=>Read(id,Kind.Manual);
    internal IReadOnlyList<(int Id,ReadResult Save)> Manuals()=>ManualIds().Select(id=>(Id:id,Save:Manual(id)))
        .OrderByDescending(item=>item.Save.Entry?.SavedAt??DateTimeOffset.MinValue).ThenByDescending(item=>item.Id).ToArray();
    internal Entry? Latest()=>Manuals().Select(item=>item.Save.Entry).Append(Automatic().Entry).OfType<Entry>()
        .OrderByDescending(entry=>entry.SavedAt).ThenByDescending(entry=>entry.Revision).FirstOrDefault();

    IEnumerable<int> ManualIds()
    {
        if(!Directory.Exists(directory))return [];
        return Directory.EnumerateFiles(directory,"manual-*.json*").Select(System.IO.Path.GetFileName)
            .Select(name=>name!.EndsWith(".json.bak",StringComparison.Ordinal)?name[..^9]:name.EndsWith(".json",StringComparison.Ordinal)?name[..^5]:"")
            .Where(name=>name.StartsWith("manual-",StringComparison.Ordinal)&&name.Length>=15)
            .Select(name=>int.TryParse(name.AsSpan(7),out int id)&&id>0&&name==$"manual-{id:D8}"?id:0).Where(id=>id>0).Distinct().Order();
    }

    ReadResult Read(int id,Kind kind)
    {
        var path=FilePath(id,kind);
        var entry=ReadFile(path,id,kind);
        if(entry is not null)return new(Status.Available,entry);
        if(UnsupportedVersion(path))return new(Status.Unreadable,null); // never downgrade a newer valid envelope
        var backup=ReadFile(path+".bak",id,kind);
        if(backup is not null)return new(Status.Recovered,backup);
        return new(File.Exists(path)||Directory.Exists(path)||File.Exists(path+".bak")||Directory.Exists(path+".bak")?Status.Unreadable:Status.Empty,null);
    }

    // Explicit recovery action only. Keep both original byte streams, even
    // if one is from an unsupported version. Never replace a valid auto here.
    internal bool ShelterUnreadableAutomatic()
    {
        lock(gate)
        {
            if(Automatic().Status!=Status.Unreadable)return false;
            string recovery=System.IO.Path.Combine(directory,"recovery","automatic-"+Guid.NewGuid().ToString("N"));
            string path=FilePath(0,Kind.Automatic);
            List<(string Original,string Sheltered)> moved=[];
            try
            {
                Directory.CreateDirectory(recovery);
                foreach(var source in new[]{path,path+".bak"}.Where(File.Exists))
                {
                    var destination=System.IO.Path.Combine(recovery,System.IO.Path.GetFileName(source));
                    File.Move(source,destination,false);
                    moved.Add((source,destination));
                }
                if(moved.Count>0&&Automatic().Status==Status.Empty)return true;
            }
            catch(Exception e)when(StorageError(e)){ }
            // If rollback itself is obstructed, the original bytes still exist
            // intact in the unique recovery directory, never overwritten.
            foreach(var pair in moved.AsEnumerable().Reverse())
                try{File.Move(pair.Sheltered,pair.Original,false);}catch(Exception e)when(StorageError(e)){ }
            return false;
        }
    }

    internal bool WriteAutomatic(NativePrologueSave.Snapshot snapshot,long? playSeconds=null)=>Write(0,Kind.Automatic,snapshot,playSeconds);
    internal bool ReplaceManual(int id,NativePrologueSave.Snapshot snapshot,long? playSeconds=null)=>Write(id,Kind.Manual,snapshot,playSeconds);
    internal Entry? CreateManual(NativePrologueSave.Snapshot snapshot,long? playSeconds=null)
    {
        if(!NativePrologueSave.Valid(snapshot)||playSeconds is <0)return null;
        lock(gate)
        {
            try
            {
                int previousId=ManualIds().DefaultIfEmpty().Max();
                if(previousId==int.MaxValue)return null;
                var entry=new Entry(Version,previousId+1,Kind.Manual,1,Now(),playSeconds,snapshot);
                return WriteEntry(entry,false)?entry:null;
            }
            catch(Exception e)when(StorageError(e)){return null;}
        }
    }

    bool Write(int id,Kind kind,NativePrologueSave.Snapshot snapshot,long? playSeconds)
    {
        if(!NativePrologueSave.Valid(snapshot)||playSeconds is <0)return false;
        lock(gate)
        {
            var target=Read(id,kind);
            // Corrupt/unsupported material is never overwritten implicitly.
            if(target.Status==Status.Unreadable||kind==Kind.Manual&&!target.Occupied)return false;
            var revision=target.Entry?.Revision??0;
            if(revision==long.MaxValue)return false;
            var entry=new Entry(Version,id,kind,revision+1,Now(),playSeconds,snapshot);
            return WriteEntry(entry);
        }
    }

    // Called only at the first launch of the new store. This is a one-way COPY,
    // not a destructive move. An unreadable current save is not silently replaced
    // by the much older Camp file.
    internal ImportResult ImportLegacy(string prologuePath,string campPath)
    {
        lock(gate)
        {
            try
            {
                var marker=System.IO.Path.Combine(directory,ImportMarker);
                if(File.Exists(marker)||Automatic().Occupied||ManualIds().Any())return ImportResult.AlreadyDone;
                string? source=File.Exists(prologuePath)?prologuePath:File.Exists(campPath)?campPath:null;
                if(source is null)return ImportResult.None;
                NativePrologueSave.Snapshot? snapshot=source==prologuePath?NativePrologueSave.Read(source):ReadLegacyCamp(source);
                if(!NativePrologueSave.Valid(snapshot))return ImportResult.Unreadable;
                var dated=File.GetLastWriteTimeUtc(source);
                var entry=new Entry(Version,1,Kind.Manual,1,new DateTimeOffset(dated),null,snapshot!);
                if(!WriteEntry(entry,false))return ImportResult.Failed;
                // The imported save is already safe. If the marker can't be
                // written, the presence of the manual save also prevents a second import.
                try{AtomicWrite(marker,[1],false);}catch(Exception e)when(StorageError(e)){ }
                return ImportResult.Imported;
            }
            catch(Exception e)when(StorageError(e)){return ImportResult.Failed;}
        }
    }

    sealed record LegacyCamp(int Version,float X,float Y,int Phase,bool Follow,string? GivenName=null);
    static NativePrologueSave.Snapshot? ReadLegacyCamp(string path)
    {
        try
        {
            var bytes=BoundedRead(path);
            var old=bytes is null?null:JsonSerializer.Deserialize<LegacyCamp>(bytes);
            if(old is not {Version:1,Phase:>=0 and <=4}||!float.IsFinite(old.X)||!float.IsFinite(old.Y))return null;
            string name=old.GivenName?.Trim()??"";
            // The real Camp restore recovers positions against its current mask.
            // Older Camp saves have no inventory or arrival stage; do not invent them.
            var snapshot=new NativePrologueSave.Snapshot(NativePrologueSave.Version,"camp",name,old.X,old.Y,old.Follow,old.Phase);
            return NativePrologueSave.Valid(snapshot)?snapshot:null;
        }
        catch(Exception e)when(StorageError(e)||e is JsonException){return null;}
    }

    static bool Valid(Entry? entry,int slot,Kind kind)=>entry is {Version:Version,Revision:>0}&&entry.Id==slot&&entry.Kind==kind&&
        entry.SavedAt!=default&&entry.PlaySeconds is null or >=0&&NativePrologueSave.Valid(entry.Snapshot);
    static Entry? ReadFile(string path,int slot,Kind kind)
    {
        try
        {
            var bytes=BoundedRead(path);
            var entry=bytes is null?null:JsonSerializer.Deserialize<Entry>(bytes,Options);
            return Valid(entry,slot,kind)?entry:null;
        }
        catch(Exception e)when(StorageError(e)||e is JsonException){return null;}
    }
    static bool UnsupportedVersion(string path)
    {
        try
        {
            var bytes=BoundedRead(path);if(bytes is null)return false;
            using var document=JsonDocument.Parse(bytes);
            var root=document.RootElement;
            if(root.ValueKind!=JsonValueKind.Object)return false;
            if(Unknown(root,Version))return true;
            if(!root.TryGetProperty("Snapshot",out var snapshot)||snapshot.ValueKind!=JsonValueKind.Object)return false;
            if(Unknown(snapshot,NativePrologueSave.Version)&&Unknown(snapshot,NativePrologueSave.NoOoluthVersion))return true;
            return snapshot.TryGetProperty("NoOoluth",out var forest)&&forest.ValueKind==JsonValueKind.Object&&Unknown(forest,NoOoluthProgress.Version);
        }
        catch(Exception e)when(StorageError(e)||e is JsonException){return false;}
        static bool Unknown(JsonElement element,int accepted)=>element.TryGetProperty("Version",out var version)&&
            version.ValueKind==JsonValueKind.Number&&version.TryGetInt32(out int actual)&&actual!=accepted;
    }
    static byte[]? BoundedRead(string path)
    {
        using var stream=File.OpenRead(path);
        if(stream.Length is <=0 or >MaxBytes)return null;
        byte[] bytes=new byte[stream.Length];stream.ReadExactly(bytes);return bytes;
    }

    bool WriteEntry(Entry entry,bool overwrite=true)
    {
        if(!Valid(entry,entry.Id,entry.Kind))return false;
        var path=FilePath(entry.Id,entry.Kind);
        try
        {
            var bytes=JsonSerializer.SerializeToUtf8Bytes(entry,Options);
            if(bytes.Length>MaxBytes)return false;
            // Keep the last known valid primary. Never copy a corrupt primary
            // onto a good backup. If backup writing fails, leave primary untouched.
            if(overwrite&&ReadFile(path,entry.Id,entry.Kind) is {} previous)
                AtomicWrite(path+".bak",JsonSerializer.SerializeToUtf8Bytes(previous,Options),true);
            AtomicWrite(path,bytes,overwrite);
            return true;
        }
        catch(Exception e)when(StorageError(e)||e is JsonException){return false;}
    }

    static bool StorageError(Exception e)=>e is IOException or UnauthorizedAccessException;
    static void AtomicWrite(string path,byte[] bytes,bool overwrite)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {file.Write(bytes);file.Flush(flushToDisk:true);}
            File.Move(temporary,path,overwrite);
        }
        finally{try{File.Delete(temporary);}catch(Exception e)when(StorageError(e)){}}
    }
}
