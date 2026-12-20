using System.Security.Cryptography;
using System.Text.Json;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Rewards.SelectReward;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallRewardOrder(Guid RequestId, Guid CombatId, Guid OfferId, Guid ChoiceId, long ExpectedRunRevision);

public sealed record SpatialHallRewardClaimView(RunDto Run, Guid OfferId, Guid ChoiceId,
    RewardOfferDto? Offer, Guid? GroundItemId);

/// <summary>Settles only the Watcher's actual reward, without a remote Player mutation.</summary>
public sealed class SpatialRunHallCombatRewards(ISpatialRunCombatTransaction transactions,
    IRewardOfferRepository rewards, IRunRepository runs, ICatalogContentGateway catalog)
{

    private sealed record PendingReading(RewardOfferDto? Offer);

    public async Task<RewardOfferDto?> ReadPendingAsync(SpatialRunScope scope, CancellationToken ct)
    {
        var reading = await transactions.ExecuteAsync(scope with { OrdinaryBattle = true }, async (run, _, token) =>
        {
            var Site = SpatialPatrol.Resolve(run);
            if (run.Status != RunStatus.Active || run.GetSpatialHallReward(Site) is not { } id
                || run.PendingRewardOfferId != id)
                return new PendingReading(null);
            var offer = await rewards.GetByIdAsync(id, token);
            return new PendingReading(offer is { IsPending: true, Source: RewardSource.Combat }
                ? RewardOfferDto.FromDomain(offer) : null);
        }, ct);
        return reading?.Offer;
    }

    public Task<SpatialHallRewardClaimView?> ClaimAsync(SpatialRunScope scope, SpatialHallRewardOrder order, CancellationToken ct) =>
        transactions.ExecuteAsync<SpatialHallRewardClaimView>(scope with { OrdinaryBattle = true }, async (run, _, token) =>
        {
            var Site = SpatialPatrol.Resolve(run, order.CombatId);
            var start = run.GetSpatialHallEngagementReceipt(run.CurrentRoomId, Site);
            if (start?.CombatId.Value != order.CombatId || run.GetSpatialHallReward(Site)?.Value != order.OfferId
                || run.GetSpatialHallEncounterState(run.CurrentRoomId, Site) != SpatialHallEncounterState.Won)
                throw new NotFoundException("RewardOffer", order.OfferId);

            var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(order)));
            var id = new RewardOfferId(order.OfferId);
            if (run.GetSpatialHallRewardClaim(Site) is { } previous)
            {
                if (previous.RequestId != order.RequestId || previous.Fingerprint != fingerprint)
                    throw new ConflictException("Cette récompense a déjà été choisie.");
                // The aggregate rewrite cascades consumed offers; the authenticated receipt
                // still proves the chosen IDs and the ground item without recreating the offer.
                return new(RunDto.FromDomain(run), order.OfferId, order.ChoiceId, null, previous.GroundItemId);
            }

            var offer = await rewards.GetByIdAsync(id, token);
            if (offer is not { Source: RewardSource.Combat }) throw new NotFoundException("RewardOffer", order.OfferId);

            if (run.Status != RunStatus.Active || !offer.IsPending || run.PendingRewardOfferId != id
                || run.Revision != order.ExpectedRunRevision || run.HasActiveCombat)
                throw new ConflictException("Cette offre ou cette traversée a changé. Actualise avant de réessayer.");
            if (order.RequestId == Guid.Empty || start.RequestId == order.RequestId
                || run.GetSpatialHallTurnFingerprint(Site, order.RequestId) is not null)
                throw new ConflictException("Cette commande ne correspond pas au choix du butin.");

            var choice = offer.Choices.SingleOrDefault(candidate => candidate.Id.Value == order.ChoiceId);
            if (choice is null || choice.PalaceShardCost != 0
                || choice.RewardType is not (RewardType.TemporaryItem or RewardType.Decline))
                throw new ConflictException("Ce choix n'est pas proposé après ce combat.");

            CatalogItemDefinitionSnapshot? definition = null;
            if (choice.RewardType == RewardType.TemporaryItem)
            {
                var key = SelectRewardCommandHandler.ParseItemDefinitionKey(choice.PayloadKey);
                if (key is null) throw new ConflictException("Le butin ne correspond pas à un objet du Catalogue.");
                var result = await catalog.GetItemDefinitionByKeyAsync(key, token);
                if (result.IsFailure) throw new ConflictException("Le Catalogue ne peut pas charger cet objet pour le moment.");
                definition = result.Value;
            }

            var groundItem = SelectRewardCommandHandler.ApplyCombatChoice(run, choice, definition);
            if (definition is not null)
                run.AppendJournalEntry(RunJournalNarrator.DescribeItemFound(run.CurrentRoom.CatalogBinding?.DisplayName,
                    definition.DisplayName));
            offer.SelectChoice(choice.Id);
            run.RecordSpatialHallRewardClaim(Site, id, order.RequestId, fingerprint, groundItem);
            run.ClearPendingRewardOffer();
            await runs.UpdateAsync(run, token);
            return new(RunDto.FromDomain(run), order.OfferId, order.ChoiceId, RewardOfferDto.FromDomain(offer), groundItem?.Value);
        }, ct);
}
