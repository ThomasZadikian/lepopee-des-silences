internal static class NativeProfile
{
    internal const string MenuScene="res://MainMenu.tscn";
    internal const string ClearingScene="res://ClearingIntro.tscn";
    internal const string CampScene="res://Camp.tscn";
    internal const string TempleDepthObjective="Rejoindre la pièce au fond du temple";
    internal const string TempleScene="res://TempleScene.tscn";
    internal const string GalleryScene="res://TempleGallery.tscn";
    internal static string Name { get; set; } = "";
    internal static bool ResumeCamp { get; set; }
    internal static bool NewPrologue { get; set; }
    internal static bool ArrivingFromClearing { get; set; }
    internal static NativePrologueSave.Snapshot? Resume { get; set; }
    internal static NativePrologueInventory Inventory { get; set; } = new();

    // No current story event invokes IntroduceArtsFromStory. Existing and new
    // saves remain locked until that future, explicit milestone.
    internal static bool ArtsIntroduced => Inventory.ArtsIntroduced;
    internal const string ArtsLockedReason="Les Arts ne sont pas encore accessibles.";

    internal static string DisplayName => Name.Trim().Length == 0 ? "Porteur" : Name.Trim();
    internal static string Dialogue(string value) => value.Replace("[[PLAYER]]", DisplayName, StringComparison.Ordinal);
    internal static string CampSavePath => Godot.ProjectSettings.GlobalizePath("user://camp-v1.json");
}
