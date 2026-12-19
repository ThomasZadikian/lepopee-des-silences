namespace Leds.GameEngine.Domain.Runs;

/// <summary>Persisted run markers shared by the encounter, combat and exit settlement.</summary>
public static class HallCrackedTrayEffects
{
    public const string Help = "hall.cracked-tray.help";
    public const string Watch = "hall.cracked-tray.watch";
    public const string Report = "hall.cracked-tray.report";
    public const string WatchConsumed = "hall.cracked-tray.watch.consumed";
    public const string ReportConsumed = "hall.cracked-tray.report.consumed";

    public const int HelpPalaceShards = 50;
    public const int WatchPalaceShards = 25;
    public const int HelpDamagePercent = 2;
    public const int WatchMajordomeReductionPercent = 50;

    public static int DeferredPalaceShards(Run run) =>
        run.MemoryFragments.Contains(Help, StringComparer.Ordinal) ? HelpPalaceShards
        : run.MemoryFragments.Contains(Watch, StringComparer.Ordinal) ? WatchPalaceShards
        : 0;
}
