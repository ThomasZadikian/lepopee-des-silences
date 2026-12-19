using Leds.Player.Application.Abstractions;
using Leds.Player.Domain.Players;
using MediatR;

namespace Leds.Player.Application.Internal.ConsumeRunOutcome;

public sealed class ConsumeRunOutcomeCommandHandler
    : IRequestHandler<ConsumeRunOutcomeCommand, ConsumeRunOutcomeResponse>
{
    private readonly IPlayerProfileRepository _profileRepository;
    private readonly IProcessedIntegrationEventRepository _processedEvents;
    private readonly TimeProvider _timeProvider;

    public ConsumeRunOutcomeCommandHandler(
        IPlayerProfileRepository profileRepository,
        IProcessedIntegrationEventRepository processedEvents,
        TimeProvider timeProvider)
    {
        _profileRepository = profileRepository;
        _processedEvents = processedEvents;
        _timeProvider = timeProvider;
    }

    public Task<ConsumeRunOutcomeResponse> Handle(
        ConsumeRunOutcomeCommand request,
        CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        return _processedEvents.ExecuteOnceAsync(
            request.EventId, request.EventType, now.UtcDateTime,
            token => ApplyAsync(request, now, token), cancellationToken);
    }

    private sealed record PalaceMemory(Guid RunId, Guid PlayerId, string Theme);

    private async Task<ConsumeRunOutcomeResponse> ApplyAsync(
        ConsumeRunOutcomeCommand request,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (request.EventType == "CombatVictoryPalaceShardsIntegrationEvent")
        {
            var credit = System.Text.Json.JsonSerializer.Deserialize<CombatPalaceShardPayload>(request.PayloadJson);
            return await ApplyPalaceShardsAsync(request, credit?.CombatId, credit?.PlayerId,
                credit?.Amount, now, cancellationToken);
        }
        if (request.EventType == "MerchantSalePalaceShardsIntegrationEvent")
        {
            var credit = System.Text.Json.JsonSerializer.Deserialize<MerchantSalePalaceShardPayload>(request.PayloadJson);
            return await ApplyPalaceShardsAsync(request, credit?.OfferId, credit?.PlayerId,
                credit?.Amount, now, cancellationToken);
        }

        if (request.EventType == "HallTreasurePalaceShardsIntegrationEvent")
        {
            var credit = System.Text.Json.JsonSerializer.Deserialize<HallTreasurePalaceShardPayload>(request.PayloadJson);
            return await ApplyPalaceShardsAsync(request, credit?.NodeId, credit?.PlayerId,
                credit?.Amount, now, cancellationToken);
        }

        if (request.EventType == "ServantPalierPalaceShardsIntegrationEvent")
        {
            var credit = System.Text.Json.JsonSerializer.Deserialize<ServantPalierShardPayload>(request.PayloadJson);
            if (request.EventVersion != "v1" || credit?.Amount is not (25 or 50))
                return new(false, "Invalid servant payout.");
            return await ApplyPalaceShardsAsync(request, credit.RunId, credit.PlayerId, credit.Amount, now, cancellationToken);
        }

        if (request.EventType == "ServantRelationshipFactIntegrationEvent")
        {
            var fact = System.Text.Json.JsonSerializer.Deserialize<ServantRelationshipPayload>(request.PayloadJson);
            if (request.EventVersion != "v1" || fact is null || fact.RunId == Guid.Empty || fact.PlayerId == Guid.Empty
                || fact.Choice is not ("help" or "report"))
                return new(false, "Invalid servant relationship fact.");

            var historical = fact.LegacyNodeId.HasValue;
            if (historical && (fact.LegacyNodeId != request.EventId || fact.LegacyNodeId == Guid.Empty
                    || fact.OccurredAtUtc.HasValue || !HasTimestamp(fact.SourceRunStartedAtUtc))
                || !historical && (!HasTimestamp(fact.OccurredAtUtc) || fact.SourceRunStartedAtUtc.HasValue))
                return new(false, "Invalid servant relationship chronology.");
            var id = new PlayerId(fact.PlayerId);
            var owner = await _processedEvents.LockPlayerAsync(id, cancellationToken)
                ? await _profileRepository.GetByIdAsync(id, cancellationToken) : null;
            if (owner is null) return new(false, "Player not found.");

            var key = ServantRelationshipHistory.BuildKey(fact.RunId, fact.Choice);
            if (!owner.HasPermanentUnlock(key))
            {
                var unlockType = historical ? ServantRelationshipHistory.HistoricalUnlockType
                    : ServantRelationshipHistory.UnlockType;
                var chronology = (fact.OccurredAtUtc ?? fact.SourceRunStartedAtUtc)!.Value.ToUniversalTime();
                owner.GrantPermanentUnlock(key, unlockType, fact.RunId, chronology);
                owner.Touch(now);
                await _profileRepository.SaveAsync(owner, cancellationToken);
            }
            return new(true, null);
        }

        if (request.EventType == "PalaceMemoryIntegrationEvent")
        {
            var memory = System.Text.Json.JsonSerializer.Deserialize<PalaceMemory>(request.PayloadJson);
            if (request.EventVersion != "v1" || memory is null || memory.RunId == Guid.Empty ||
                memory.PlayerId == Guid.Empty || memory.Theme is not ("ordinaire" or "deuil" or "fete" or
                    "melancolique" or "hostile" or "assoupi" or "curieux" or "bienveillant" or "oublie"))
                return new ConsumeRunOutcomeResponse(false, "Invalid palace memory.");
            var id = new PlayerId(memory.PlayerId);
            var owner = await _processedEvents.LockPlayerAsync(id, cancellationToken)
                ? await _profileRepository.GetByIdAsync(id, cancellationToken) : null;
            if (owner is null) return new ConsumeRunOutcomeResponse(false, "Player not found.");
            var key = $"memory.{memory.Theme}.1";
            if (!owner.HasPermanentUnlock(key))
            {
                owner.GrantPermanentUnlock(key, "PalaceMemory", memory.RunId, now);
                owner.Touch(now);
                await _profileRepository.SaveAsync(owner, cancellationToken);
            }
            return new ConsumeRunOutcomeResponse(true, null);
        }

        var payload = System.Text.Json.JsonSerializer.Deserialize<RunOutcomePayload>(request.PayloadJson);

        if (payload is null)
        {
            return new ConsumeRunOutcomeResponse(false, "Invalid payload.");
        }

        var playerId = new PlayerId(payload.PlayerId);
        var profile = await _processedEvents.LockPlayerAsync(playerId, cancellationToken)
            ? await _profileRepository.GetByIdAsync(playerId, cancellationToken)
            : null;

        if (profile is null)
        {
            return new ConsumeRunOutcomeResponse(false, $"Player '{payload.PlayerId}' not found.");
        }

        switch (request.EventType)
        {
            case "RunCompletedIntegrationEvent":
                profile.Progression.IncrementRunsCompleted();
                break;
            case "RunFailedIntegrationEvent":
                profile.Progression.IncrementRunsFailed();
                break;
            case "RunAbandonedIntegrationEvent":
                profile.Progression.IncrementRunsAbandoned();
                break;
            default:
                return new ConsumeRunOutcomeResponse(false, $"Unknown event type: {request.EventType}");
        }

        profile.Touch(now);

        await _profileRepository.SaveAsync(profile, cancellationToken);

        return new ConsumeRunOutcomeResponse(true, null);
    }

    private async Task<ConsumeRunOutcomeResponse> ApplyPalaceShardsAsync(
        ConsumeRunOutcomeCommand request, Guid? creditId, Guid? ownerId, int? amount,
        DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (creditId is not { } id || id == Guid.Empty || id != request.EventId
            || ownerId is not { } owner || owner == Guid.Empty || amount is not > 0)
            return new(false, "Invalid Palace-shard payout.");

        var playerId = new PlayerId(owner);
        var profile = await _processedEvents.LockPlayerAsync(playerId, cancellationToken)
            ? await _profileRepository.GetByIdAsync(playerId, cancellationToken)
            : null;
        if (profile is null)
            return new(false, $"Player '{owner}' not found.");

        profile.Progression.AwardCurrency(amount.Value);
        profile.Touch(now);
        await _profileRepository.SaveAsync(profile, cancellationToken);
        return new(true, null);
    }

    private static bool HasTimestamp(DateTimeOffset? timestamp) => timestamp.HasValue && timestamp.Value != default;
    private sealed record ServantRelationshipPayload(Guid RunId, Guid PlayerId, string Choice, DateTimeOffset? OccurredAtUtc,
        DateTimeOffset? SourceRunStartedAtUtc, Guid? LegacyNodeId);
    private sealed record ServantPalierShardPayload(Guid RunId, Guid PlayerId, int Amount);
    private sealed record HallTreasurePalaceShardPayload(Guid NodeId, Guid PlayerId, int Amount);
    private sealed record MerchantSalePalaceShardPayload(Guid OfferId, Guid PlayerId, int Amount);
    private sealed record CombatPalaceShardPayload(Guid CombatId, Guid PlayerId, int Amount);
}

internal sealed record RunOutcomePayload(
    Guid EventId,
    DateTime OccurredAtUtc,
    Guid RunId,
    Guid PlayerId,
    string Seed,
    int FinalDepth,
    string GeneratorVersion);
