using Godot;
using System.Text.Json;

// Device preferences are independent of campaigns and manual archives.
internal sealed record PlayerPreferences(bool ReduceMotion=false,bool Parallax=true,bool Contrast=false,
    bool InstantText=false,int Volume=100,Key Book=Key.C,Key Map=Key.M,Key Arts=Key.R)
{
    // Stable definition keys only. A favorite never grants possession or reveals an item.
    public string[]? FavoriteItems {get;init;}
    internal static readonly bool ForceReduced=OS.GetCmdlineUserArgs().Contains("--reduced-motion");
    internal static readonly bool ForceFlat=OS.GetCmdlineUserArgs().Contains("--no-parallax");
    static readonly bool Testing=OS.GetCmdlineUserArgs().Any(a=>a.EndsWith("-smoke",StringComparison.Ordinal));
    static string FileName=>ProjectSettings.GlobalizePath("user://preferences.json");
    internal static PlayerPreferences Current {get;private set;}=Testing?new():Read(FileName);
    internal bool Reduced=>ForceReduced||ReduceMotion;
    internal bool Depth=>Parallax&&!ForceFlat&&!Reduced;
    internal static bool Available(Key k)=>k is >=Key.A and <=Key.Z and not
        (Key.A or Key.D or Key.E or Key.Q or Key.S or Key.W or Key.Z);
    internal bool Valid=>Volume is >=0 and <=100 && Available(Book)&&Available(Map)&&Available(Arts)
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
        Current=this;
        GameControls.ApplyShortcuts(this);
        ApplyVolume();
        return true;
    }

    internal void ApplyVolume()
    {
        AudioServer.SetBusVolumeDb(0,Mathf.LinearToDb(Math.Max(Volume,1)/100f));
        AudioServer.SetBusMute(0,Volume==0);
    }
}
