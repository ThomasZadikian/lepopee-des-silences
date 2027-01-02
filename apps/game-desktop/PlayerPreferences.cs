using Godot;
using System.Text.Json;

// Device preferences are independent of campaigns and manual archives.
internal sealed record PlayerPreferences(bool ReduceMotion=false,bool Parallax=true,bool Contrast=false,
    bool InstantText=false,int Volume=100,Key Book=Key.C,Key Map=Key.M,Key Arts=Key.R)
{
    // Stable definition keys only. A favorite never grants possession or reveals an item.
    public string[]? FavoriteItems {get;init;}
    // Old preference files contain only the master volume. These defaults
    // preserve that setting and provide a quieter initial footfall mix.
    public int MusicVolume {get;init;}=100;
    public int AmbienceVolume {get;init;}=65;
    public int EffectsVolume {get;init;}=100;
    public int FootstepsVolume {get;init;}=35;
    public bool Fullscreen {get;init;}=false;
    internal static readonly bool ForceReduced=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    internal static readonly bool ForceFlat=OS.GetCmdlineUserArgs().Contains("--no-parallax");
    static readonly bool Testing=OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke",StringComparison.Ordinal));
    static string FileName=>ProjectSettings.GlobalizePath("user://preferences.json");
    internal static PlayerPreferences Current {get;private set;}=Testing?new():Read(FileName);
    internal bool Reduced=>ForceReduced||ReduceMotion;
    internal bool Depth=>Parallax&&!ForceFlat&&!Reduced;
    internal static bool Available(Key k)=>k is >=Key.A and <=Key.Z and not
        (Key.A or Key.D or Key.E or Key.Q or Key.S or Key.W or Key.Z);
    internal bool Valid=>Volume is >=0 and <=100 && MusicVolume is >=0 and <=100
        && AmbienceVolume is >=0 and <=100 && EffectsVolume is >=0 and <=100
        && FootstepsVolume is >=0 and <=100 && Available(Book)&&Available(Map)&&Available(Arts)
        &&Book!=Map&&Book!=Arts&&Map!=Arts;

    internal static PlayerPreferences Read(string path)
    {
        try
        {
            if(File.Exists(path)&&JsonSerializer.Deserialize<PlayerPreferences>(File.ReadAllText(path)) is {Valid:true} data)return data;
        }
        catch(Exception ex) when(ex is JsonException or IOException or UnauthorizedAccessException)
        {GD.Print("Préférences illisibles, valeurs par défaut utilisées.");}
        return new();
    }

    internal bool Write(string path)
    {
        if(!Valid)return false;
        string pending=path+".tmp";
        try
        {
            File.WriteAllText(pending,JsonSerializer.Serialize(this));
            File.Move(pending,path,true);
            return true;
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return false;}
    }

    internal bool Save()
    {
        if(!Valid||(!Testing&&!Write(FileName)))return false;
        bool modeChanged=Current.Fullscreen!=Fullscreen;
        Current=this;
        if(modeChanged)NativeWindowDisplay.Apply(Fullscreen);
        GameControls.ApplyShortcuts(this);
        ApplyVolume();
        return true;
    }

    internal void ApplyVolume()=>GameAudio.Apply(this);
}

/// <summary>One mixer for all native scenes. Category gains are independent,
/// and cave buses feed their parent category after applying local reverb.</summary>
internal static class GameAudio
{
    internal const string Music="Musique", Ambience="Ambiance", Effects="Foley", Footsteps="Pas";
    internal const string CaveEffects="FoleyGrotte", CaveFootsteps="PasGrotte";

    static int Ensure(string name, string send="Master", bool cave=false)
    {
        int i=AudioServer.GetBusIndex(name);
        if(i>=0)return i;
        AudioServer.AddBus();i=AudioServer.BusCount-1;AudioServer.SetBusName(i,name);
        AudioServer.SetBusSend(i,send);
        if(cave)AudioServer.AddBusEffect(i,new AudioEffectReverb{RoomSize=.57f,Damping=.66f,Wet=.15f,Dry=.85f});
        return i;
    }
    internal static void EnsureBuses()
    {
        Ensure(Music);Ensure(Ambience);Ensure(Effects);Ensure(Footsteps);
        Ensure(CaveEffects,Effects,true);Ensure(CaveFootsteps,Footsteps,true);
    }
    internal static void Apply(PlayerPreferences p)
    {
        EnsureBuses();
        void Volume(int i,int percentage)
        {
            AudioServer.SetBusVolumeDb(i,Mathf.LinearToDb(Math.Max(percentage,1)/100f));
            AudioServer.SetBusMute(i,percentage==0);
        }
        Volume(0,p.Volume);
        Volume(AudioServer.GetBusIndex(Music),p.MusicVolume);
        Volume(AudioServer.GetBusIndex(Ambience),p.AmbienceVolume);
        Volume(AudioServer.GetBusIndex(Effects),p.EffectsVolume);
        Volume(AudioServer.GetBusIndex(Footsteps),p.FootstepsVolume);
    }
}
