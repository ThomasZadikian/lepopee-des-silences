internal static class NativeProfile
{
    internal const string MenuScene="res://MainMenu.tscn";
    internal const string ClearingScene="res://ClearingIntro.tscn";
    internal const string CampScene="res://Camp.tscn";
    internal const string TempleDepthObjective="Rejoindre la pièce au fond du temple";
    internal const string TempleScene="res://TempleScene.tscn";
    internal const string GalleryScene="res://TempleGallery.tscn";
    internal const string FolieScene="res://TempleFolie.tscn";
    internal const string FernScene="res://TempleFern.tscn";
    internal const string CorridorScene="res://TempleCorridor.tscn";
    internal const string ConclusionScene="res://PrologueConclusion.tscn";
    internal const string GrottoScene="res://TempleGrotto.tscn";
    internal const string LentillesScene="res://TempleLentilles.tscn";
    internal const string NoOoluthScene="res://NoOoluth.tscn";
    internal static string Name { get; set; } = "";
    internal static bool ResumeCamp { get; set; }
    internal static bool NewPrologue { get; set; }
    internal static bool ArrivingFromClearing { get; set; }
    internal static WorldClock WorldTime {get;set;}=new();
    static NativePrologueSave.Snapshot? resume;
    internal static NativePrologueSave.Snapshot? Resume
    {
        get=>resume;
        set
        {
            resume=value;
            // Direct native handoffs (including battle returns) preserve the
            // precise saved time; consuming the checkpoint does not reset it.
            if(value?.Scene!="noooluth"&&value?.WorldTime is {} time){WorldTime=new();WorldTime.Restore(time);}
        }
    }
    // UI receipts live across scene handoffs but never in saved progression.
    internal static QuestNoticeQueue QuestNotices{get;set;}=new();
    internal static Leds.GameEngine.Application.Runs.ExplorationVeilCycle VeilCycle {get;set;}=new();
    internal static NativePrologueInventory Inventory { get; set; } = new();
    internal static NoOoluthProgress NoOoluth { get; set; } = new();

    // Unlocked by the authored lesson in the chamber of lenses.
    internal static bool ArtsIntroduced => Inventory.ArtsIntroduced;
    internal const string ArtsLockedReason="Les Arts ne sont pas encore accessibles.";

    internal static string DisplayName => Name.Trim().Length == 0 ? "Porteur" : Name.Trim();
    internal static string Dialogue(string value) => value.Replace("[[PLAYER]]", DisplayName, StringComparison.Ordinal);
    internal static string CampSavePath => Godot.ProjectSettings.GlobalizePath("user://camp-v1.json");
}
