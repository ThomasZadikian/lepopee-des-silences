namespace Leds.GameEngine.Application.IntegrationEvents;

public sealed record HallTreasurePalaceShardsIntegrationEvent(Guid NodeId, Guid RunId, Guid PlayerId, int Amount);
