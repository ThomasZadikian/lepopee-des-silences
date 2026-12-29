using Godot;

// Compatibility facade. No’Ooluth consumes the common clock; the
// astronomical subsystem alone predicts the climate of the next day.
internal static class NoOoluthSeasonClock
{
    internal const float DaySeconds=WorldClock.DaySeconds, HalfDaySeconds=WorldClock.HalfDaySeconds, HourSeconds=WorldClock.HourSeconds;
    internal static bool Valid(int day,float elapsed)=>WorldClock.Valid(day,elapsed);
    internal static float Night(float elapsed)=>WorldClock.Night(elapsed);
    internal static bool IsNight(float elapsed)=>WorldClock.IsNight(elapsed);
    internal static float Dawn(float elapsed)=>WorldClock.Dawn(elapsed);
    internal static float Dusk(float elapsed)=>WorldClock.Dusk(elapsed);
    internal static string Phase(float elapsed)=>WorldClock.Phase(elapsed);
    internal static string Clock(float elapsed)=>WorldClock.Clock(elapsed);
    internal static void Verify()
    {
        if(DaySeconds!=4500||HalfDaySeconds!=2250||IsNight(2249.9f)||!IsNight(2250)||Night(0)!=0||Night(3400)<.99f||Night(4499)>.01f||Valid(0,0)||Valid(1,4500)||Phase(0)!="Aube"||Phase(2100)!="Crépuscule"||Phase(2250)!="Nuit"||Clock(0)!="06:00"||Clock(2250)!="18:00")
            throw new InvalidOperationException("Cycle jour/nuit : une saison de 75 min, deux demi-journées et crépuscules progressifs.");
    }
}
