using Godot;

// One predicted astronomical phase = 24 fictional hours. The integration
// samples are kept independent of the player's real-time clock.
internal static class NoOoluthSeasonClock
{
    internal const float DaySeconds=75*60, HalfDaySeconds=DaySeconds/2, HourSeconds=DaySeconds/24;
    internal static bool Valid(int day,float elapsed)=>day>=1&&float.IsFinite(elapsed)&&elapsed>=0&&elapsed<DaySeconds;
    internal static float Night(float elapsed)
    {
        float phase=elapsed/DaySeconds;
        return Mathf.SmoothStep(.465f,.51f,phase)*(1-Mathf.SmoothStep(.955f,1f,phase));
    }
    internal static bool IsNight(float elapsed)=>elapsed>=HalfDaySeconds;
    internal static float Dawn(float elapsed)=>1-Mathf.SmoothStep(0,HourSeconds*1.35f,elapsed);
    internal static float Dusk(float elapsed)=>Mathf.SmoothStep(HalfDaySeconds-HourSeconds*1.5f,HalfDaySeconds,elapsed)*(1-Mathf.SmoothStep(HalfDaySeconds,HalfDaySeconds+HourSeconds*.5f,elapsed));
    internal static string Phase(float elapsed)=>IsNight(elapsed)?"Nuit":elapsed<HourSeconds*1.35f?"Aube":elapsed>=HalfDaySeconds-HourSeconds*1.5f?"Crépuscule":"Jour";
    internal static string Clock(float elapsed)
    {
        // 06:00 is dawn; 18:00 is the first hour of the twelve-hour night.
        int minutes=(360+(int)(elapsed/DaySeconds*1440))%1440;
        return $"{minutes/60:D2}:{minutes%60:D2}";
    }
    internal static void Verify()
    {
        if(DaySeconds!=4500||HalfDaySeconds!=2250||IsNight(2249.9f)||!IsNight(2250)||Night(0)!=0||Night(3400)<.99f||Night(4499)>.01f||Valid(0,0)||Valid(1,4500)||Phase(0)!="Aube"||Phase(2100)!="Crépuscule"||Phase(2250)!="Nuit"||Clock(0)!="06:00"||Clock(2250)!="18:00")
            throw new InvalidOperationException("Cycle jour/nuit : une saison de 75 min, deux demi-journées et crépuscules progressifs.");
    }
}
