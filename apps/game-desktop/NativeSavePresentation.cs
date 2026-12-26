using System.Globalization;

// A single player-facing metadata vocabulary for the title and the archive.
internal static class NativeSavePresentation
{
    static readonly CultureInfo French=CultureInfo.GetCultureInfo("fr-FR");
    internal static string Name(NativeSaveArchive.Entry entry)=>string.IsNullOrWhiteSpace(entry.Snapshot.Name)?"Porteur":entry.Snapshot.Name.Trim()+" Hisore";
    internal static string Location(NativeSaveArchive.Entry entry)=>entry.Snapshot switch
    {
        {Scene:"corridor",Completed:true}=>"Prologue terminé",
        {Scene:"noooluth",NoOoluth:{} forest}=>"No’Ooluth · "+NoOoluthProgress.RegionName(forest.RegionId),
        _=>NativePrologueTravel.RoomName(entry.Snapshot.Scene)
    };
    internal static string Date(NativeSaveArchive.Entry entry)=>entry.SavedAt.ToLocalTime().ToString("dd/MM/yyyy · HH:mm",French);
    internal static string Duration(NativeSaveArchive.Entry entry)
    {
        if(entry.PlaySeconds is not {} seconds)return "Durée inconnue";
        return seconds<60?$"{seconds} s":$"{seconds/3600} h {(seconds%3600)/60:00}";
    }
    internal static string Details(NativeSaveArchive.Entry entry)=>$"{Location(entry)} · {Duration(entry)} · {Date(entry)}";
}
