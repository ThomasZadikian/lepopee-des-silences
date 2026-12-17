namespace Leds.GameEngine.Domain.Combats;

/// <summary>
/// Internal reserve for historical snapshots and explicit developer scenarios.
/// Campaign encounters use Unrated and never derive a tier from a node.
/// </summary>
public enum RiskTier
{
    Unrated = 0,
    Calme = 1,
    Tendu = 2,
    Dangereux = 3,
    Perilleux = 4,
    Fatal = 5,
}
