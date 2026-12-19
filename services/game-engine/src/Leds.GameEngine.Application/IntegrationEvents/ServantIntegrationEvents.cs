namespace Leds.GameEngine.Application.IntegrationEvents;

public sealed record ServantRelationshipFactIntegrationEvent(Guid RunId, Guid PlayerId, string Choice,
    DateTimeOffset? OccurredAtUtc, DateTimeOffset? SourceRunStartedAtUtc = null, Guid? LegacyNodeId = null);

// The run ID is the stable outbox and Player receipt ID for this one-per-run payout.
public sealed record ServantPalierPalaceShardsIntegrationEvent(Guid RunId, Guid PlayerId, int Amount);
