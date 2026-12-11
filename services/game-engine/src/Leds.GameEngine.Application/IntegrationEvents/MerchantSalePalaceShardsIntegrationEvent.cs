namespace Leds.GameEngine.Application.IntegrationEvents;

public sealed record MerchantSalePalaceShardsIntegrationEvent(Guid OfferId, Guid RunId, Guid PlayerId, int Amount);
