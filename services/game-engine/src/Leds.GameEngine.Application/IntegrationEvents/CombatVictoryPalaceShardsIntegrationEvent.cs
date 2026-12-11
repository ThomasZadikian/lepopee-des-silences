namespace Leds.GameEngine.Application.IntegrationEvents;

/// <summary>The combat ID is also the idempotency key of its one Palace-currency grant.</summary>
public sealed record CombatVictoryPalaceShardsIntegrationEvent(Guid CombatId, Guid RunId, Guid PlayerId, int Amount);
