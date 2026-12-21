using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Rewards;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.Extensions.Logging;

namespace Leds.GameEngine.Application.Runs.Spatial;

public interface ISpatialHallCurrencyDebit
{
    Task<bool> TrySpendOnceAsync(Guid playerId, Guid purchaseId, int amount, CancellationToken ct);
}

public sealed record SpatialHallMerchantOrder(Guid RequestId, [property: JsonRequired] long ExpectedRunRevision,
    [property: JsonRequired] long ExpectedMovementRevision, [property: JsonRequired] int ExpectedGeometryRevision,
    string? Action, Guid? ItemId = null);

public sealed record SpatialHallMerchantRecovery(Guid AttemptId);
public sealed record SpatialHallMerchantBuyQuote(string DefinitionKey, string DisplayName, int Price, string Description);
public sealed record SpatialHallMerchantSellQuote(Guid ItemId, string DisplayName, int Price, string Description);
public sealed record SpatialHallMerchantTrade(string Action, int Price);
public sealed record SpatialHallMerchantView(string SiteId, SpatialCell ApproachCell, double Range, bool CanInteract,
    long RunRevision, string State, SpatialHallMerchantBuyQuote? Purchase, IReadOnlyList<SpatialHallMerchantSellQuote> Sales,
    Guid? PendingAttemptId, SpatialHallMerchantTrade? LastTrade);
public enum SpatialHallMerchantStatus
{
    Purchased, Sold, Replayed, Pending, InsufficientFunds, NotFound, BadRequest, Busy, Traded, StaleRun, StaleMovement,
    StaleGeometry, NotArrived, OutOfRange, Obscured, DuplicatePayload, NotOffered, BagFull,
}
public sealed record SpatialHallMerchantResult(SpatialHallMerchantStatus Status, SpatialHallMerchantView? View = null, RunDto? Run = null);

public sealed class SpatialRunHallMerchant(ISpatialRunCombatTransaction transactions, ISpatialHallPreviewLayout layout,
    IRunRepository runs, IOutboxWriter outbox, ICatalogContentGateway catalog, ISpatialHallCurrencyDebit debit,
    TimeProvider time, ILogger<SpatialRunHallMerchant> logger, bool counterOpen = SpatialRunHallMerchant.OpenInHall)
{
    // The Hall has no trading site. Preserve receipts and pending debit recovery for older runs.
    public const bool OpenInHall = false;

    private sealed record MerchantDecision(SpatialHallMerchantResult Result, SpatialMerchantIntent? Resume = null);
    private sealed record MerchantReading(SpatialHallMerchantView? View);

    public async Task<SpatialHallMerchantView?> ReadAsync(SpatialRunScope scope, CancellationToken ct)
    {
        if (layout.Hall.Merchant is not { } site) return null;
        var reading = await transactions.ExecuteAsync(scope, async (run, snapshot, token) =>
            new MerchantReading(run.Status != RunStatus.Active || (!counterOpen && run.GetSpatialMerchantIntent() is null) ? null : View(run, snapshot, site,
                counterOpen && run.CanUseSpatialHallMerchant ? await ReadStockAsync(token) : null)), ct);
        return reading?.View;
    }

    public async Task<SpatialHallMerchantResult> TradeAsync(SpatialRunScope scope, SpatialHallMerchantOrder order, CancellationToken ct)
    {
        if (order.RequestId == Guid.Empty || order.ExpectedRunRevision is < 0 or long.MaxValue ||
            order.ExpectedMovementRevision < 0 || order.ExpectedGeometryRevision < 1 ||
            (order.Action is not ("buy" or "sell")) ||
            (order.Action == "buy" ? order.ItemId is not null : order.ItemId is null || order.ItemId == Guid.Empty))
            return new(SpatialHallMerchantStatus.BadRequest);

        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(order)));
        var decision = await transactions.ExecuteAsync(scope,
            (run, snapshot, token) => ReserveOrSellAsync(run, snapshot, order, fingerprint, token), ct);
        var result = await ConfirmOutsideEngineTransactionAsync(scope, decision, ct);
        if (result.Status == SpatialHallMerchantStatus.InsufficientFunds)
            result = result with { View = await ReadAsync(scope, ct) ?? result.View };
        return result;
    }

    public async Task<SpatialHallMerchantResult> RecoverAsync(SpatialRunScope scope, SpatialHallMerchantRecovery order, CancellationToken ct)
    {
        if (order.AttemptId == Guid.Empty) return new(SpatialHallMerchantStatus.BadRequest);
        var decision = await transactions.ExecuteAsync(scope, (run, snapshot, _) =>
        {
            if (layout.Hall.Merchant is not { } site) return Task.FromResult(Reject(SpatialHallMerchantStatus.NotFound));
            if (run.GetSpatialMerchantAttemptReceipt(order.AttemptId) is { Action: "buy" } prior)
                return Task.FromResult(FromReceipt(run, snapshot, site, prior, replay: true));
            var intent = run.GetSpatialMerchantIntent();
            return Task.FromResult(intent?.AttemptId == order.AttemptId
                ? new MerchantDecision(new(SpatialHallMerchantStatus.Pending, View(run, snapshot, site, null)), intent)
                : Reject(SpatialHallMerchantStatus.NotFound));
        }, ct);
        var result = await ConfirmOutsideEngineTransactionAsync(scope, decision, ct);
        if (result.Status == SpatialHallMerchantStatus.InsufficientFunds)
            result = result with { View = await ReadAsync(scope, ct) ?? result.View };
        return result;
    }

    private async Task<MerchantDecision> ReserveOrSellAsync(Run run, SpatialPreviewSession? snapshot,
        SpatialHallMerchantOrder order, string fingerprint, CancellationToken ct)
    {
        if (layout.Hall.Merchant is not { } site) return Reject(SpatialHallMerchantStatus.NotFound);
        if (run.GetSpatialMerchantReceipt(order.RequestId) is { } receipt)
            return receipt.Fingerprint == fingerprint ? FromReceipt(run, snapshot, site, receipt, replay: true)
                : Reject(SpatialHallMerchantStatus.DuplicatePayload);
        if (run.GetSpatialMerchantIntent() is { } prior)
            return prior.RequestId != order.RequestId ? Reject(SpatialHallMerchantStatus.Busy)
                : prior.Fingerprint != fingerprint ? Reject(SpatialHallMerchantStatus.DuplicatePayload)
                : new(new(SpatialHallMerchantStatus.Pending, View(run, snapshot, site, null)), prior);
        if (!counterOpen) return Reject(SpatialHallMerchantStatus.NotFound);
        if (run.CurrentRoom.EntranceMerchantTraded)
            return new(new(SpatialHallMerchantStatus.Traded, View(run, snapshot, site, null)));
        if (!run.CanUseSpatialHallMerchant) return Reject(SpatialHallMerchantStatus.Busy);
        if (run.Revision != order.ExpectedRunRevision) return Reject(SpatialHallMerchantStatus.StaleRun);
        var profile = layout.Hall;
        if (order.ExpectedGeometryRevision != profile.GeometryRevision
            || snapshot is not null && (snapshot.LayoutKey != profile.Key || snapshot.GeometryRevision != profile.GeometryRevision))
            return Reject(SpatialHallMerchantStatus.StaleGeometry);
        if (snapshot is null || snapshot.OwnerId != run.PlayerId || snapshot.RoomInstanceId != run.CurrentRoomId.Value)
            return Reject(SpatialHallMerchantStatus.NotArrived);
        if (snapshot.MovementRevision != order.ExpectedMovementRevision) return Reject(SpatialHallMerchantStatus.StaleMovement);
        if (snapshot.Receipts.Any(entry => entry.Order.RequestId == order.RequestId))
            return Reject(SpatialHallMerchantStatus.DuplicatePayload);
        if (Proximity(snapshot, site) is { } status) return Reject(status);

        var attemptId = Guid.NewGuid(); // The client request ID is scoped; Player uses a globally unique server ID.
        if (order.Action == "sell" && order.ItemId is { } id)
        {
            var item = run.RunItems.SingleOrDefault(item => item.Id.Value == id);
            if (item is null || MerchantTrade.SalePrice(item) is not > 0) return Reject(SpatialHallMerchantStatus.NotOffered);
            var price = MerchantTrade.SalePrice(item);
            var sale = run.SellSpatialHallItem(order.RequestId, attemptId, item.Id, price, fingerprint);
            await outbox.WriteAsync(new MerchantSalePalaceShardsIntegrationEvent(attemptId, run.Id.Value, run.PlayerId, price), ct);
            await runs.UpdateAsync(run, ct);
            return FromReceipt(run, snapshot, site, sale);
        }

        var tea = await ReadStockAsync(ct);
        if (tea is null) return Reject(SpatialHallMerchantStatus.NotOffered);
        var reserved = CatalogRunItemMapper.Create(tea, quantity: 1);
        if (!run.CanReceiveMerchantItem(reserved)) return Reject(SpatialHallMerchantStatus.BagFull);
        var purchasePrice = ItemPricing.ForRarity(tea.Rarity);
        var intent = run.ReserveSpatialMerchantPurchase(order.RequestId, attemptId, fingerprint, reserved, purchasePrice);
        // Persist the actual merchant offer solely as the in-flight reservation, never when browsing.
        // Its ID is the same legacy safe-point lock used by movement and all spatial interactions.
        var offer = RewardOffer.Rehydrate(new RewardOfferId(attemptId), RewardSource.EntranceMerchant,
            [RewardChoice.Create(RewardType.TemporaryItem, tea.DisplayName, tea.Description, tea.Key, palaceShardCost: purchasePrice)],
            RewardOfferState.Pending);
        await runs.UpdateWithRewardAsync(run, offer, ct);
        return new(new(SpatialHallMerchantStatus.Pending, View(run, snapshot, site, null)), intent);
    }

    private async Task<SpatialHallMerchantResult> ConfirmOutsideEngineTransactionAsync(
        SpatialRunScope scope, MerchantDecision? decision, CancellationToken ct)
    {
        if (decision is null) return new(SpatialHallMerchantStatus.NotFound);
        if (decision.Resume is not { } intent) return decision.Result;

        bool succeeded;
        try
        {
            // Database lock is released and intent committed before external I/O. Concurrent
            // calls deliberately use the same Player idempotency key and the same frozen price.
            succeeded = await debit.TrySpendOnceAsync(scope.OwnerId, intent.AttemptId, intent.Price, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Spatial merchant purchase {AttemptId} is still pending remote confirmation", intent.AttemptId);
            return decision.Result;
        }

        try
        {
            var settled = await transactions.ExecuteAsync(scope, async (run, snapshot, token) =>
            {
                if (layout.Hall.Merchant is not { } site) return decision;
                if (run.GetSpatialMerchantAttemptReceipt(intent.AttemptId) is { } previous)
                    return FromReceipt(run, snapshot, site, previous, replay: true);
                if (run.GetSpatialMerchantIntent() != intent) return decision; // Do not apply a debit to any other intent.
                var receipt = run.SettleSpatialMerchantPurchase(intent.AttemptId, succeeded);
                await runs.UpdateAsync(run, token);
                return FromReceipt(run, snapshot, site, receipt);
            }, ct);
            return settled?.Result ?? decision.Result;
        }
        catch (Leds.GameEngine.Application.Common.Exceptions.ConflictException)
        {
            // A response can be lost or another exact settlement can race. The same receipt
            // is safe to recover after reload, without another debit or duplicate delivery.
            return decision.Result;
        }
    }

    private async Task<CatalogItemDefinitionSnapshot?> ReadStockAsync(CancellationToken ct)
    {
        try
        {
            var tea = await catalog.GetItemDefinitionByKeyAsync(HallMerchantStock.ItemKey, ct);
            return tea.IsSuccess && tea.Value.Key == HallMerchantStock.ItemKey
                && tea.Value.Category == "Consumable" && tea.Value.Lifecycle == "RuntimeRunOnly"
                && tea.Value.Rarity == "Rare"
                && !string.IsNullOrWhiteSpace(tea.Value.DisplayName) && !string.IsNullOrWhiteSpace(tea.Value.Description)
                ? tea.Value : null;
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "The published Hall Comptoir stock could not be read");
            return null;
        }
    }

    private SpatialHallMerchantView View(Run run, SpatialPreviewSession? snapshot, SpatialPreviewSite site,
        CatalogItemDefinitionSnapshot? stock)
    {
        var pending = run.GetSpatialMerchantIntent();
        var last = run.GetSpatialMerchantCompletedTrade();
        var canInteract = snapshot is not null && snapshot.OwnerId == run.PlayerId && snapshot.RoomInstanceId == run.CurrentRoomId.Value
            && snapshot.LayoutKey == layout.Hall.Key && snapshot.GeometryRevision == layout.Hall.GeometryRevision
            && run.Status == RunStatus.Active && run.CurrentRoom.State == RoomState.Active && !run.HasActiveCombat
            && (!run.HasPendingRewardOffer || pending is not null) && Proximity(snapshot, site) is null;
        return new("comptoir-du-hall", site.Anchor, site.RangeInWorldUnits, canInteract, run.Revision,
            pending is not null ? "pending" : run.CurrentRoom.EntranceMerchantTraded ? "traded" : "available",
            stock is not null && run.CanUseSpatialHallMerchant ? new(stock.Key, stock.DisplayName, ItemPricing.ForRarity(stock.Rarity), stock.Description) : null,
            counterOpen && run.CanUseSpatialHallMerchant ? run.RunItems.Select(item => new SpatialHallMerchantSellQuote(
                item.Id.Value, item.DisplayName, MerchantTrade.SalePrice(item), item.Description)).Where(quote => quote.Price > 0).ToArray() : [],
            pending?.AttemptId, last is null ? null : new(last.Action, last.Price));
    }

    private SpatialHallMerchantStatus? Proximity(SpatialPreviewSession snapshot, SpatialPreviewSite site)
    {
        var profile = layout.Hall;
        var position = SpatialHallPreviewService.ReadPosition(snapshot, profile, time.GetUtcNow());
        if (!position.HasArrived) return SpatialHallMerchantStatus.NotArrived;
        var dx = position.LastReachedCell.Column - site.Anchor.Column;
        var dz = position.LastReachedCell.Row - site.Anchor.Row;
        var range = site.RangeInWorldUnits / profile.CellSize;
        if (dx * dx + dz * dz > range * range) return SpatialHallMerchantStatus.OutOfRange;
        return profile.Grid.HasLineOfSight(position.LastReachedCell, site.Anchor) ? null : SpatialHallMerchantStatus.Obscured;
    }

    private MerchantDecision FromReceipt(Run run, SpatialPreviewSession? snapshot, SpatialPreviewSite site,
        SpatialMerchantReceipt receipt, bool replay = false) => new(new(
        !receipt.Succeeded ? SpatialHallMerchantStatus.InsufficientFunds : replay ? SpatialHallMerchantStatus.Replayed
            : receipt.Action == "buy" ? SpatialHallMerchantStatus.Purchased : SpatialHallMerchantStatus.Sold,
        View(run, snapshot, site, null), RunDto.FromDomain(run)));

    private static MerchantDecision Reject(SpatialHallMerchantStatus status) => new(new(status));
}
