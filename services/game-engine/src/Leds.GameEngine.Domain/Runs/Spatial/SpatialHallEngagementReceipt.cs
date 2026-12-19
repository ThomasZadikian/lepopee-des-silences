using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Domain.Runs.Spatial;

/// <summary>The accepted identity of the one start allowed for an authored site in this room.</summary>
public sealed record SpatialHallEngagementReceipt(Guid RequestId, long ExpectedRunRevision,
    long ExpectedMovementRevision, int ExpectedGeometryRevision, CombatId CombatId);
