namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Canonical side-battle base damage before affinity, critical and situational modifiers.</summary>
public static class TacticalDamageFormula
{
    public const double MinimumVariation = 0.85;
    public const double MaximumVariation = 1.15;
    private const double StatStability = 20;
    private const double MaximumStatAdvantage = 5;

    public static int CalculateBaseDamage(
        int skillPower,
        int attack,
        int defense,
        double deterministicRoll)
    {
        if (skillPower <= 0 || attack < 0)
            return 0;

        var roll = Math.Clamp(deterministicRoll, 0.0, 1.0);
        var variation = MinimumVariation
            + ((MaximumVariation - MinimumVariation) * roll);
        var scaled = skillPower * DirectStatMultiplier(attack, defense) * variation;
        return (int)Math.Min(int.MaxValue, Math.Round(scaled, MidpointRounding.AwayFromZero));
    }

    private static double DirectStatMultiplier(int attack, int defense)
    {
        var safeDefense = Math.Max(0, defense);
        // Equal stats leave the skill's power unchanged, including at 0/0.
        // Normalize the gap with a positive baseline so zero defense is just
        // another point on the curve. The favored side's advantage approaches
        // ×5 smoothly; favoring defense applies the reciprocal, not a second rule.
        var max = Math.Max(attack, safeDefense);
        var min = Math.Min(attack, safeDefense);
        var advantage = 1 + (MaximumStatAdvantage - 1) * (max - min) / (max + StatStability);
        return attack >= safeDefense ? advantage : 1 / advantage;
    }
}
