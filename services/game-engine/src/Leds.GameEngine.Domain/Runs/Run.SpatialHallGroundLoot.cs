using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs;

public enum SpatialHallGroundLootMutation
{
    Applied,
    Busy,
    ItemNotFound,
    ReplacementUnavailable,
    BagFull,
}

public sealed partial class Run
{
    private const int GroundLootReceiptLimit = 32;

    public bool CanRecoverSpatialHallLoot => ExplorationMode == ExplorationMode.Spatial && Mode == RunMode.Normal
        && Status == RunStatus.Active && (CurrentRoom.IsEntranceHall || CurrentRoom.IsPalier) && CurrentRoom.State == RoomState.Active
        && !CurrentRoom.CurrentNodeId.HasValue && !HasActiveCombat && !HasPendingRewardOffer;

    public IReadOnlyCollection<RunItem> GetSpatialHallGroundLoot(NodeId site)
    {
        if (ExplorationMode != ExplorationMode.Spatial || Mode != RunMode.Normal
            || Status != RunStatus.Active || !(CurrentRoom.IsEntranceHall || CurrentRoom.IsPalier) || CurrentRoom.State != RoomState.Active
            || GetSpatialHallEncounterState(CurrentRoomId, site) != SpatialHallEncounterState.Won
            || GetSpatialHallRewardClaim(site) is not { GroundItemId: { } claimed })
            return [];

        var deposits = SpatialHallGroundLootPrefix(site) + "deposit:";
        return _runItems.Where(item => item.IsOnGround && item.GroundRoomId == CurrentRoomId.Value && item.Quantity > 0
            && (item.Id.Value == claimed || _memoryFragments.Contains(deposits + item.Id.Value.ToString("N"))))
            .ToArray();
    }

    public string? GetSpatialHallGroundLootFingerprint(NodeId site, Guid requestId)
    {
        var prefix = SpatialHallGroundLootReceiptPrefix(site) + requestId.ToString("N") + ":";
        var receipt = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        return receipt?[prefix.Length..];
    }

    private string SpatialHallGroundLootPrefix(NodeId site) => SpatialHallSitePrefix(CurrentRoomId, site) + "pile:";
    private string SpatialHallGroundLootReceiptPrefix(NodeId site) => SpatialHallGroundLootPrefix(site) + "request:";

    /// <summary>Collect or exchange a proven drop; proximity is validated against the locked world by the caller.</summary>
    public SpatialHallGroundLootMutation RecoverSpatialHallGroundLoot(
        NodeId site, RunItemId itemId, RunItemId? heldItemId, Guid requestId, string fingerprint)
    {
        if (!CanRecoverSpatialHallLoot)
            return SpatialHallGroundLootMutation.Busy;
        if (requestId == Guid.Empty || fingerprint.Length != 64 || !fingerprint.All(Uri.IsHexDigit)
            || GetSpatialHallGroundLootFingerprint(site, requestId) is not null)
            throw new ArgumentException("The ground loot command requires a new scoped receipt.");

        var groundItem = GetSpatialHallGroundLoot(site).SingleOrDefault(item => item.Id == itemId);
        if (groundItem is null)
            return SpatialHallGroundLootMutation.ItemNotFound;
        if (heldItemId is { } held)
        {
            if (held == itemId || IsRunItemEquipped(held) || !RunItems.Any(item => item.Id == held && item.Quantity > 0))
                return SpatialHallGroundLootMutation.ReplacementUnavailable;
            SwapGroundItemIntoInventory(itemId, held);
        }
        else if (!TryCollectGroundItem(groundItem))
            return SpatialHallGroundLootMutation.BagFull;

        var prefix = SpatialHallGroundLootPrefix(site);
        _memoryFragments.Remove(prefix + "deposit:" + itemId.Value.ToString("N"));
        if (heldItemId is { } deposited)
            _memoryFragments.Add(prefix + "deposit:" + deposited.Value.ToString("N"));

        var requests = SpatialHallGroundLootReceiptPrefix(site);
        var obsolete = _memoryFragments.Where(value => value.StartsWith(requests, StringComparison.Ordinal))
            .Reverse().Skip(GroundLootReceiptLimit - 1).ToHashSet(StringComparer.Ordinal);
        _memoryFragments.RemoveAll(obsolete.Contains);
        _memoryFragments.Add($"{requests}{requestId:N}:{fingerprint}");
        return SpatialHallGroundLootMutation.Applied;
    }
}
