using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Rewards.SelectReward;

public sealed class SelectRewardCommandHandler
    : IRequestHandler<SelectRewardCommand, SelectRewardResponse>
{
    private readonly IRunRepository _runRepository;
    private readonly IRewardOfferRepository _rewardOfferRepository;
    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly IPlayerProfileGateway _playerProfileGateway;
    private readonly IOutboxWriter? _outboxWriter;

    public SelectRewardCommandHandler(
        IRunRepository runRepository,
        IRewardOfferRepository rewardOfferRepository,
        ICatalogContentGateway catalogContentGateway,
        IPlayerProfileGateway playerProfileGateway,
        IOutboxWriter? outboxWriter = null)
    {
        _runRepository = runRepository;
        _rewardOfferRepository = rewardOfferRepository;
        _catalogContentGateway = catalogContentGateway;
        _playerProfileGateway = playerProfileGateway;
        _outboxWriter = outboxWriter;
    }

    public async Task<SelectRewardResponse> Handle(
        SelectRewardCommand request,
        CancellationToken cancellationToken)
    {
        var runId = new RunId(request.RunId);

        var run = await _runRepository.GetByIdAsync(runId, cancellationToken);

        if (run is null)
        {
            throw new NotFoundException("Run", request.RunId);
        }

        if (!run.HasPendingRewardOffer)
        {
            throw new DomainException("Run has no pending reward offer.");
        }

        var rewardOffer = await _rewardOfferRepository.GetByIdAsync(
            run.PendingRewardOfferId!.Value,
            cancellationToken);

        if (rewardOffer is null)
        {
            throw new NotFoundException("RewardOffer", run.PendingRewardOfferId!.Value);
        }

        if (!rewardOffer.IsPending)
        {
            throw new DomainException("Only a pending reward offer can be selected.");
        }

        var isMerchant = MerchantTrade.IsMerchant(rewardOffer);
        if (isMerchant && request.RequesterPlayerId != run.PlayerId)
            throw new NotFoundException("RewardOffer", rewardOffer.Id.Value);

        var choiceId = new RewardChoiceId(request.ChoiceId);

        // Resolve the choice first (validates it exists in the offer) before mutating state.
        var selectedChoice = rewardOffer.Choices.SingleOrDefault(choice => choice.Id == choiceId)
            ?? throw new DomainException("Reward choice was not found in the offer.");

        if (HallMerchantStock.IsRetiredPurchase(run, rewardOffer, selectedChoice))
            throw new ConflictException("Cet article ne fait plus partie du stock du Comptoir du Hall.");

        if (selectedChoice.RewardType == RewardType.MerchantSale)
            return await SellAsync(run, rewardOffer, selectedChoice, cancellationToken);

        // A selected combat drop belongs to this traversal, even if it is eligible for
        // the permanent backpack later. Non-combat offers keep their existing direct grant.
        var combatLoot = rewardOffer.Source is RewardSource.Combat or RewardSource.Elite
            or RewardSource.Rare or RewardSource.RoomBoss;
        CatalogItemDefinitionSnapshot? itemDefinition = null;
        if (selectedChoice.RewardType == RewardType.TemporaryItem)
        {
            var defKey = ParseItemDefinitionKey(selectedChoice.PayloadKey);
            if (defKey is not null)
            {
                var definitionResult = await _catalogContentGateway.GetItemDefinitionByKeyAsync(defKey, cancellationToken);
                if (definitionResult.IsSuccess)
                {
                    itemDefinition = definitionResult.Value;
                }
            }
        }

        var merchantPurchase = isMerchant && selectedChoice.RewardType == RewardType.TemporaryItem;
        RunItem? purchasedItem = null;
        if (merchantPurchase)
        {
            if (itemDefinition is null)
                throw new DomainException("Cet article n’est plus disponible au Catalogue.");
            if (!itemDefinition.IsPermanentEligible)
            {
                purchasedItem = CatalogRunItemMapper.Create(itemDefinition, quantity: 1, sourceRewardOptionId: choiceId.Value);
                if (!run.CanReceiveMerchantItem(purchasedItem))
                    throw new DomainException("La besace n’a plus de place pour cet article.");
            }
        }

        if (selectedChoice.PalaceShardCost > 0
            && !await _playerProfileGateway.TrySpendCurrencyAsync(
                run.PlayerId, selectedChoice.PalaceShardCost, cancellationToken))
            throw new DomainException("Fonds insuffisants pour cet achat.");

        if (merchantPurchase && rewardOffer.Source == RewardSource.EntranceMerchant)
            run.RecordEntranceMerchantTrade();

        RunItemId? groundItemId = null;
        if (!combatLoot && itemDefinition is { IsPermanentEligible: true })
        {
            var ownerId = run.PlayerSnapshot!.Characters.First().CharacterId;
            var origin = merchantPurchase
                ? new RunItemOrigin(RunItemOriginKind.Merchant, run.CurrentRoom.CatalogBinding?.DisplayName)
                : run.GetRewardItemOrigin(selectedChoice, combatReward: false);
            if (origin is not null)
                await _playerProfileGateway.AddPermanentItemsWithOriginAsync(
                    run.PlayerId, ownerId, [itemDefinition.Key], run.Id.Value, origin, cancellationToken);
            else
                await _playerProfileGateway.AddPermanentItemsAsync(
                    run.PlayerId, ownerId, [itemDefinition.Key], run.Id.Value, cancellationToken);
        }
        else if (purchasedItem is not null)
        {
            run.AddPurchasedMerchantItem(purchasedItem);
        }
        else if (combatLoot)
        {
            // Build a combat drop from structured data before applying it: descriptions can
            // contain ':', and enriching the last bag entry after merging can change another item.
            var catalogItem = itemDefinition is not null ? CatalogRunItemMapper.Create(itemDefinition, quantity: 1, sourceRewardOptionId: choiceId.Value) : null;
            groundItemId = run.ApplyReward(selectedChoice, catalogItem, respectBagCapacity: true);
        }
        else
        {
            // Leave non-combat offer effects and amounts authored by their templates unchanged.
            run.ApplyReward(selectedChoice);
            if (itemDefinition is not null)
            {
                run.EnrichLastAddedItem(
                    definitionVersion: itemDefinition.Version,
                    narrativeText: itemDefinition.NarrativeText,
                    category: itemDefinition.Category,
                    usageMode: itemDefinition.UsageMode,
                    lifecycle: itemDefinition.Lifecycle,
                    maxStack: itemDefinition.MaxStack,
                    isUsableInCombat: itemDefinition.IsUsableInCombat,
                    isUsableOutsideCombat: itemDefinition.IsUsableOutsideCombat,
                    sourceRewardOptionId: selectedChoice.Id.Value,
                    isContainer: itemDefinition.IsContainer,
                    containerCapacity: itemDefinition.ContainerCapacity,
                    isLiquid: itemDefinition.IsLiquid,
                    tacticalRange: itemDefinition.TacticalRange,
                    tacticalAreaShape: itemDefinition.TacticalAreaShape,
                    requiresLineOfSight: itemDefinition.RequiresLineOfSight);
            }
        }

        if (itemDefinition is not null)
        {
            run.AppendJournalEntry(RunJournalNarrator.DescribeItemFound(
                run.CurrentRoom.CatalogBinding?.DisplayName, itemDefinition.DisplayName));
        }

        rewardOffer.SelectChoice(choiceId);

        run.ClearPendingRewardOffer();

        await _rewardOfferRepository.UpdateAsync(rewardOffer, cancellationToken);
        await _runRepository.UpdateAsync(run, cancellationToken);

        return new SelectRewardResponse(
            RunDto.FromDomain(run),
            RewardOfferDto.FromDomain(rewardOffer),
            groundItemId?.Value);
    }

    private async Task<SelectRewardResponse> SellAsync(
        Run run, RewardOffer rewardOffer, RewardChoice choice, CancellationToken cancellationToken)
    {
        var segments = choice.PayloadKey.Split(':', StringSplitOptions.TrimEntries);
        if (!MerchantTrade.IsMerchant(rewardOffer) || segments.Length != 4
            || segments[0] != "sell" || !Guid.TryParse(segments[1], out var itemId)
            || !int.TryParse(segments[3], out var quotedPrice))
            throw new DomainException("Cette offre de revente n’est pas valide.");

        var outbox = _outboxWriter ?? throw new InvalidOperationException("La caisse du marchand est indisponible.");
        var price = run.SellMerchantItem(new RunItemId(itemId), quotedPrice);
        if (rewardOffer.Source == RewardSource.EntranceMerchant)
            run.RecordEntranceMerchantTrade();
        rewardOffer.SelectChoice(choice.Id);
        run.ClearPendingRewardOffer();
        run.AppendJournalEntry($"Vendu : {choice.Label} (+{price} Éclats du Palais).");

        // UpdateAsync replaces the persisted run graph and consumes the offer via its
        // foreign key. Stage the credit in the same transaction as the inventory change.
        await outbox.WriteAsync(new MerchantSalePalaceShardsIntegrationEvent(
            rewardOffer.Id.Value, run.Id.Value, run.PlayerId, price), cancellationToken);
        await _runRepository.UpdateAsync(run, cancellationToken);
        return new SelectRewardResponse(RunDto.FromDomain(run), RewardOfferDto.FromDomain(rewardOffer));
    }

    private static string? ParseItemDefinitionKey(string payloadKey)
    {
        // Payload format: "item:<definitionKey>:..."
        var parts = payloadKey.Split(':', StringSplitOptions.TrimEntries);
        return parts.Length >= 2 && string.Equals(parts[0], "item", StringComparison.OrdinalIgnoreCase)
            ? parts[1]
            : null;
    }

}
