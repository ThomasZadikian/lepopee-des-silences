using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    private string SpatialHallRewardPrefix(NodeId site) => SpatialHallSitePrefix(CurrentRoomId, site) + "reward:";

    public void BindSpatialHallReward(NodeId site, CombatId combat, RewardOfferId offer)
    {
        if (GetSpatialHallEngagementReceipt(CurrentRoomId, site)?.CombatId != combat
            || GetSpatialHallEncounterState(CurrentRoomId, site) != SpatialHallEncounterState.Won
            || PendingRewardOfferId != offer || GetSpatialHallReward(site) is not null)
            throw new DomainException("Le butin ne correspond pas à cette victoire spatiale.");
        _memoryFragments.Add(SpatialHallRewardPrefix(site) + offer.Value.ToString("N"));
    }

    public RewardOfferId? GetSpatialHallReward(NodeId site)
    {
        var prefix = SpatialHallRewardPrefix(site);
        var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        return stored is null ? null : new RewardOfferId(Guid.ParseExact(stored[prefix.Length..], "N"));
    }

    private string SpatialHallClaimPrefix(NodeId site) => SpatialHallSitePrefix(CurrentRoomId, site) + "claim:";

    public (Guid RequestId, string Fingerprint, Guid? GroundItemId)? GetSpatialHallRewardClaim(NodeId site)
    {
        var prefix = SpatialHallClaimPrefix(site);
        var stored = _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal));
        if (stored is null) return null;
        var fields = stored[prefix.Length..].Split(':');
        var groundItem = Guid.ParseExact(fields[2], "N");
        return (Guid.ParseExact(fields[0], "N"), fields[1], groundItem == Guid.Empty ? null : groundItem);
    }

    public void RecordSpatialHallRewardClaim(NodeId site, RewardOfferId offer, Guid requestId,
        string fingerprint, RunItemId? groundItem)
    {
        var start = GetSpatialHallEngagementReceipt(CurrentRoomId, site);
        if (start is null || start.RequestId == requestId || requestId == Guid.Empty
            || GetSpatialHallTurnFingerprint(site, requestId) is not null
            || fingerprint.Length != 64 || !fingerprint.All(Uri.IsHexDigit)
            || GetSpatialHallReward(site) != offer || PendingRewardOfferId != offer
            || GetSpatialHallRewardClaim(site) is not null)
            throw new DomainException("Le reçu de butin ne correspond pas à cette victoire spatiale.");
        _memoryFragments.Add($"{SpatialHallClaimPrefix(site)}{requestId:N}:{fingerprint}:{groundItem?.Value ?? Guid.Empty:N}");
    }
}
