namespace Leds.GameEngine.Domain.Combats.Typing;

public enum HitOutcome
{
    Landed,
    Missed,
    Dodged
}

/// <summary>Partitions a single deterministic roll between a hit, a dodge and a miss.</summary>
public static class HitChanceCalibration
{
    public const int BaseAccuracyPercent = 97;

    public static HitOutcome Resolve(double roll, int accuracyModifier, int targetEvasion)
    {
        var accuracy = (double)BaseAccuracyPercent + accuracyModifier;
        if (roll >= Math.Clamp(accuracy, 0, 100) / 100)
            return HitOutcome.Missed;

        // Only the rolls that passed accuracy but would not beat the defender's
        // evasion count as dodges. Extra accuracy can still overcome evasion.
        var chanceToLand = Math.Clamp(accuracy - Math.Max(0, targetEvasion), 0, 100) / 100;
        return roll >= chanceToLand ? HitOutcome.Dodged : HitOutcome.Landed;
    }
}
