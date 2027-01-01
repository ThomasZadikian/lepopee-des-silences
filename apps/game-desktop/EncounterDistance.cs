/// <summary>One rule for step-based encounters independent of frame rate,
/// input method, scene and the enemy population. A threshold is chosen once
/// and measured against real displacement until the saved pending encounter
/// is resolved. Existing ledgers retain their serialized record shapes.</summary>
internal sealed record EncounterDistance(int MinimumSteps,int MaximumSteps,float UnitsPerStep)
{
    internal const int DefaultMin=45,DefaultMax=65;
    // This is an authored gameplay threshold, not a visual footstep.
    // Keep 30 world units to preserve saved counters and encounter frequency.
    internal const float DefaultUnits=30f;
    internal static readonly EncounterDistance Standard=new(DefaultMin,DefaultMax,DefaultUnits);
    internal int Draw(Func<int,int,int> roll)=>roll(MinimumSteps,MaximumSteps+1);
    internal float Threshold(int steps)=>steps*UnitsPerStep;
    internal bool Pending(int steps,float distance)=>distance>=Threshold(steps);
    internal bool Valid(int steps,float distance)=>steps>=MinimumSteps&&steps<=MaximumSteps&&
        float.IsFinite(distance)&&distance>=0&&distance<=Threshold(steps);
    internal float Advance(int steps,float current,float distance)
    {
        if(!float.IsFinite(distance)||distance<0)throw new ArgumentOutOfRangeException(nameof(distance));
        return Pending(steps,current)?current:Math.Min(Threshold(steps),current+distance);
    }
}
