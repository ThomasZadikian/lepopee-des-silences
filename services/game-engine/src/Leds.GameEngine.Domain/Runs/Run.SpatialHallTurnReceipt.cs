using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    private string SpatialHallTurnPrefix(NodeId site, Guid requestId) =>
        SpatialHallSitePrefix(CurrentRoomId, site) + $"turn:{requestId:N}:";

    public string? GetSpatialHallTurnFingerprint(NodeId site, Guid requestId)
    {
        var prefix = SpatialHallTurnPrefix(site, requestId);
        return _memoryFragments.SingleOrDefault(value => value.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
    }

    // Recorded while the combat is still attached. Errors in rule execution or settlement
    // abort the transaction and leave neither the receipt nor the action behind.
    public void RecordSpatialHallTurn(NodeId site, CombatId combatId, Guid requestId, string fingerprint)
    {
        var start = GetSpatialHallEngagementReceipt(CurrentRoomId, site);
        if (start is null || start.CombatId != combatId || start.RequestId == requestId
            || requestId == Guid.Empty || fingerprint.Length != 64 || !fingerprint.All(Uri.IsHexDigit)
            || ActiveCombatId != combatId || _activeTacticalCombat is not { } combat
            || combat.Id != combatId || combat.NodeId != site || combat.RoomId != CurrentRoomId
            || !_memoryFragments.Contains(SpatialHallActiveReceipt(combat))
            || GetSpatialHallTurnFingerprint(site, requestId) is not null)
            throw new DomainException("Le reçu ne correspond pas au tour d’une rencontre spatiale active.");
        _memoryFragments.Add(SpatialHallTurnPrefix(site, requestId) + fingerprint);
    }
}
