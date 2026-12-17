namespace Leds.GameEngine.Domain.Runs;

/// <summary>Acquisition as observed by the run, independent of where the item is now.</summary>
public sealed record RunItemOrigin(RunItemOriginKind Kind, string? RoomName = null, string? ActorName = null);

public enum RunItemOriginKind
{
    Exploration,
    Merchant,
    Gift,
    Combat,
    GroundLoot,
    DevTools,
    Starter,
    Mixed
}
