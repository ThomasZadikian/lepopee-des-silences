namespace Leds.GameEngine.Application.Combats.EnemyTurns.Ai;

/// <summary>Tuning constants for the combat threat statistic.</summary>
internal static class ThreatTuning
{
    /// <summary>Threat per point of vitality damage dealt to an enemy.</summary>
    public const double ThreatPerVitalityDamage = 1.0;

    /// <summary>Threat per point of damage absorbed by an enemy's guard.</summary>
    public const double ThreatPerGuardAbsorbed = 0.5;

    /// <summary>Threat per point of vitality healed on an ally.</summary>
    public const double ThreatPerHealing = 0.8;

    /// <summary>Threat per point of guard granted to an ally.</summary>
    public const double ThreatPerGuardGranted = 0.5;
}
