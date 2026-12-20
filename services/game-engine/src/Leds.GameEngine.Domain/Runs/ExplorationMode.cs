namespace Leds.GameEngine.Domain.Runs;

/// <summary>How a traversal navigates rooms; independent of its gameplay RunMode.</summary>
public enum ExplorationMode
{
    LegacyNode = 0,
    Spatial = 1,
}
