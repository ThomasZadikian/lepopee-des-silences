using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Domain.Runs;

public sealed record SpatialMerchantIntent(Guid RequestId, Guid AttemptId, RunItemId ReservedItemId, int Price, string Fingerprint);
public sealed record SpatialMerchantReceipt(Guid RequestId, Guid AttemptId, string Action, int Price, bool Succeeded, string Fingerprint);

public sealed partial class Run
{
    private const int MerchantReceiptLimit = 12;
    private string SpatialMerchantPrefix => $"{SpatialHallEncounterPrefix}{CurrentRoomId.Value:N}:merchant:";
    private string SpatialMerchantIntentPrefix => SpatialMerchantPrefix + "intent:";
    private string SpatialMerchantReceiptPrefix => SpatialMerchantPrefix + "receipt:";

    public bool CanUseSpatialHallMerchant => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal
        && Status == RunStatus.Active && CurrentRoom.IsEntranceHall && CurrentRoom.State == RoomState.Active
        && !CurrentRoom.CurrentNodeId.HasValue && !HasActiveCombat && !HasPendingRewardOffer
        && !CurrentRoom.EntranceMerchantTraded;

    public SpatialMerchantIntent? GetSpatialMerchantIntent()
    {
        if (ExplorationMode != ExplorationMode.Spatial || !CurrentRoom.IsEntranceHall)
            return null;
        var prefix = SpatialMerchantIntentPrefix;
        var raw = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        if (raw is null) return null;
        var fields = raw[prefix.Length..].Split(':');
        if (fields.Length != 5 || !Guid.TryParseExact(fields[0], "N", out var requestId) || requestId == Guid.Empty
            || !Guid.TryParseExact(fields[1], "N", out var attemptId) || PendingRewardOfferId?.Value != attemptId
            || !Guid.TryParseExact(fields[2], "N", out var reservedId) || reservedId == Guid.Empty
            || !ParseMerchantPrice(fields[3], out var price) || !IsMerchantFingerprint(fields[4]))
            throw new InvalidOperationException("The saved spatial merchant intent is invalid.");
        return new(requestId, attemptId, new(reservedId), price, fields[4]);
    }

    private IReadOnlyList<SpatialMerchantReceipt> SpatialMerchantReceipts()
    {
        var prefix = SpatialMerchantReceiptPrefix;
        return _memoryFragments.Where(value => value.StartsWith(prefix, StringComparison.Ordinal)).Select(value =>
        {
            var fields = value[prefix.Length..].Split(':');
            if (fields.Length != 6 || !Guid.TryParseExact(fields[0], "N", out var requestId) || requestId == Guid.Empty
                || !Guid.TryParseExact(fields[1], "N", out var attemptId) || attemptId == Guid.Empty
                || fields[2] is not ("buy" or "sell") || !ParseMerchantPrice(fields[3], out var price)
                || fields[4] is not ("1" or "0") || !IsMerchantFingerprint(fields[5]))
                throw new InvalidOperationException("The saved spatial merchant receipt is invalid.");
            return new SpatialMerchantReceipt(requestId, attemptId, fields[2], price, fields[4] == "1", fields[5]);
        }).ToArray();
    }

    public SpatialMerchantReceipt? GetSpatialMerchantReceipt(Guid requestId) =>
        SpatialMerchantReceipts().LastOrDefault(value => value.RequestId == requestId);

    public SpatialMerchantReceipt? GetSpatialMerchantAttemptReceipt(Guid attemptId) =>
        SpatialMerchantReceipts().LastOrDefault(value => value.AttemptId == attemptId);

    public SpatialMerchantReceipt? GetSpatialMerchantCompletedTrade() =>
        SpatialMerchantReceipts().LastOrDefault(value => value.Succeeded);

    public SpatialMerchantIntent ReserveSpatialMerchantPurchase(Guid requestId, Guid attemptId,
        string fingerprint, RunItem item, int price)
    {
        if (!CanUseSpatialHallMerchant || item.DefinitionKey != TacticalCombat.ButlerTeaItem || item.Quantity != 1
            || !CanReceiveMerchantItem(item) || price != ItemPricing.ForRarity(item.Rarity.ToString())
            || attemptId == Guid.Empty || requestId == Guid.Empty || !IsMerchantFingerprint(fingerprint)
            || GetSpatialMerchantReceipt(requestId) is not null)
            throw new DomainException("Cet achat du Comptoir ne peut pas être réservé.");
        // One invisible, persisted item reserves the exact published definition and data seen
        // before any remote debit. It counts neither as bag contents nor as a ground pickup.
        item.PlaceOnGround(CurrentRoomId.Value);
        _runItems.Add(item);
        SetPendingRewardOffer(new RewardOfferId(attemptId));
        _memoryFragments.Add(FormattableString.Invariant(
            $"{SpatialMerchantIntentPrefix}{requestId:N}:{attemptId:N}:{item.Id.Value:N}:{price}:{fingerprint}"));
        return new(requestId, attemptId, item.Id, price, fingerprint);
    }

    public SpatialMerchantReceipt SettleSpatialMerchantPurchase(Guid attemptId, bool succeeded)
    {
        var intent = GetSpatialMerchantIntent();
        if (intent?.AttemptId != attemptId || Status != RunStatus.Active || CurrentRoom.EntranceMerchantTraded
            || HasActiveCombat || CurrentRoom.CurrentNodeId.HasValue)
            throw new DomainException("Aucune réservation d'achat correspondante.");
        var reserved = _runItems.Single(item => item.Id == intent.ReservedItemId && item.IsOnGround
            && item.GroundRoomId == CurrentRoomId.Value && item.DefinitionKey == TacticalCombat.ButlerTeaItem);
        if (succeeded)
        {
            // Business mutations are frozen from reservation to settlement; anything else
            // corrupting the bag must fail closed instead of trashing a paid delivery.
            if (!CanReceiveMerchantItem(reserved))
                throw new InvalidOperationException("The reserved merchant slot has unexpectedly changed.");
            _runItems.Remove(reserved);
            reserved.CollectFromGround();
            AddPurchasedMerchantItem(reserved);
            CurrentRoom.RecordEntranceMerchantTrade();
            AppendJournalEntry($"Acheté : {reserved.DisplayName} (−{intent.Price} Éclats du Palais).");
        }
        else
        {
            _runItems.Remove(reserved);
        }

        _memoryFragments.RemoveAll(value => value.StartsWith(SpatialMerchantIntentPrefix, StringComparison.Ordinal));
        ClearPendingRewardOffer();
        return RecordSpatialMerchantReceipt(new(intent.RequestId, attemptId, "buy", intent.Price, succeeded, intent.Fingerprint));
    }

    public SpatialMerchantReceipt SellSpatialHallItem(Guid requestId, Guid saleId, RunItemId itemId, int price, string fingerprint)
    {
        if (!CanUseSpatialHallMerchant || requestId == Guid.Empty || saleId == Guid.Empty
            || !IsMerchantFingerprint(fingerprint) || GetSpatialMerchantReceipt(requestId) is not null)
            throw new DomainException("Cet échange du Comptoir n’est pas disponible.");
        var item = SellHeldMerchantItem(itemId, price);
        CurrentRoom.RecordEntranceMerchantTrade();
        AppendJournalEntry($"Vendu : {item.DisplayName} (+{price} Éclats du Palais).");
        return RecordSpatialMerchantReceipt(new(requestId, saleId, "sell", price, true, fingerprint));
    }

    private SpatialMerchantReceipt RecordSpatialMerchantReceipt(SpatialMerchantReceipt receipt)
    {
        var prefix = SpatialMerchantReceiptPrefix;
        var obsolete = _memoryFragments.Where(value => value.StartsWith(prefix, StringComparison.Ordinal))
            .Reverse().Skip(MerchantReceiptLimit - 1).ToHashSet(StringComparer.Ordinal);
        _memoryFragments.RemoveAll(obsolete.Contains);
        _memoryFragments.Add(FormattableString.Invariant(
            $"{prefix}{receipt.RequestId:N}:{receipt.AttemptId:N}:{receipt.Action}:{receipt.Price}:{(receipt.Succeeded ? 1 : 0)}:{receipt.Fingerprint}"));
        return receipt;
    }

    private static bool IsMerchantFingerprint(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);

    private static bool ParseMerchantPrice(string value, out int price) =>
        int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out price)
        && price > 0;
}
