namespace Leds.GameEngine.Domain.Runs.Spatial;

/// <summary>Run-local outcome of a stable encounter site in a Hall instance.</summary>
public enum SpatialHallEncounterState
{
    Available = 0,
    Active,
    Won,
    Fled,
    Defeated,
    ScriptedDefeat,
}
