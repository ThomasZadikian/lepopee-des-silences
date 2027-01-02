namespace Leds.GameEngine.Application.Runs;

/// <summary>Session-wide exploration cadence. The cooldown begins at the end of
/// the effect, even when it is manually cancelled. No combat resource is used.</summary>
public sealed class ExplorationVeilCycle
{
    public const double DurationSeconds = 10;
    public const double RechargeSeconds = 10;
    public double ActiveRemaining { get; private set; }
    public double CooldownRemaining { get; private set; }
    public bool Active => ActiveRemaining > 0;
    public bool Ready => !Active && CooldownRemaining <= 0;

    public bool Toggle(bool allowed)
    {
        if (Active)
        {
            ActiveRemaining = 0;
            CooldownRemaining = RechargeSeconds;
            return true;
        }
        if (!allowed || !Ready) return false;
        ActiveRemaining = DurationSeconds;
        return true;
    }

    /// <returns>True when the active reveal just ended.</returns>
    public bool Advance(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds <= 0) return false;
        var wasActive = Active;
        if (wasActive)
        {
            var elapsed = Math.Min(ActiveRemaining, seconds);
            ActiveRemaining = Math.Max(0, ActiveRemaining - elapsed);
            seconds -= elapsed;
            if (ActiveRemaining <= 1e-8)
            {
                ActiveRemaining = 0;
                CooldownRemaining = RechargeSeconds;
            }
        }
        if (!Active)
        {
            CooldownRemaining = Math.Max(0, CooldownRemaining - seconds);
            if (CooldownRemaining <= 1e-8) CooldownRemaining = 0;
        }
        return wasActive && !Active;
    }
}
