using Godot;

// Universal simulation time, independent of geometry, climate, quests and
// wall-clock time. 06:00 is the start of each 24-hour day (75 real minutes).
internal sealed class WorldClock
{
    internal const float DaySeconds=75*60, HalfDaySeconds=DaySeconds/2, HourSeconds=DaySeconds/24;
    internal sealed record Snapshot(int Day=1,float Elapsed=0);
    internal static readonly Snapshot Initial=new();
    double elapsed;
    internal int Day{get;private set;}=1;
    internal float Elapsed=>Math.Min((float)elapsed,MathF.BitDecrement(DaySeconds));
    internal Snapshot Export()=>new(Day,Elapsed);
    internal static bool Valid(Snapshot? state)=>state!=null&&Valid(state.Day,state.Elapsed);
    internal static bool Valid(int day,float elapsed)=>day>=1&&float.IsFinite(elapsed)&&elapsed>=0&&elapsed<DaySeconds;
    internal void Restore(Snapshot? state)
    {
        state??=Initial;
        if(!Valid(state))throw new InvalidDataException("Horloge du monde invalide.");
        Day=state.Day;elapsed=state.Elapsed;
    }
    internal void Set(int day,float seconds)=>Restore(new(day,seconds));
    // Both exploration and world-specific systems consume this same pure
    // rollover rule. The weather controller may prepare a new season before
    // committing the returned time, rather than coupling weather to the clock.
    internal static Snapshot Advanced(Snapshot state,float seconds)
    {
        if(!Valid(state))throw new ArgumentOutOfRangeException(nameof(state));
        return Preview(state.Day,state.Elapsed,seconds);
    }
    internal Snapshot PreviewAdvance(float seconds)=>Preview(Day,elapsed,seconds);
    static Snapshot Preview(int day,double elapsed,float seconds)
    {
        if(!float.IsFinite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        double total=elapsed+seconds,days=Math.Floor(total/DaySeconds);
        if(days>int.MaxValue-day)throw new OverflowException("Limite de jours atteinte.");
        return new(day+(int)days,Math.Min((float)(total-days*DaySeconds),MathF.BitDecrement(DaySeconds)));
    }
    internal int Advance(float seconds)
    {
        if(!float.IsFinite(seconds)||seconds<0)throw new ArgumentOutOfRangeException(nameof(seconds));
        double total=elapsed+seconds,days=Math.Floor(total/DaySeconds);
        if(days>int.MaxValue-Day)throw new OverflowException("Limite de jours atteinte.");
        Day+=(int)days;elapsed=total-days*DaySeconds;return (int)days;
    }
    internal void NextDawn()=>Set(checked(Day+1),0);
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
        int minutes=(360+(int)(elapsed/DaySeconds*1440))%1440;
        return $"{minutes/60:D2}:{minutes%60:D2}";
    }
    internal static float NaturalLight(float elapsed)=>1-Night(elapsed)*.96f;
    internal static Color ArenaTint(float elapsed)
    {
        // Only scenery and actors receive this tint; the combat interface
        // is drawn separately with its normal colors.
        var color=Colors.White.Lerp(new Color(.49f,.58f,.78f),Night(elapsed));
        return color.Lerp(new Color(1.05f,.79f,.65f),Math.Max(Dawn(elapsed)*.10f,Dusk(elapsed)*.35f)*(1-Night(elapsed)));
    }
}
