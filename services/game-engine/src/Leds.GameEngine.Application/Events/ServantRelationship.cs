using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Events;

public static class ServantRelationship
{
    internal const string PassageConfirmed = "hall.cracked-tray.passage-confirmed";

    public static Task StageChoiceAsync(IOutboxWriter? outbox, Run run, MapNode node, string choiceId,
        CancellationToken cancellationToken)
    {
        if (outbox is null || !HallCrackedTray.IsNode(node))
            return Task.CompletedTask;
        return StageVerifiedChoiceAsync(outbox, run, choiceId, DateTimeOffset.UtcNow, cancellationToken);
    }

    /// <summary>Called after a graph or spatial authority records an accepted choice.</summary>
    internal static Task StageVerifiedChoiceAsync(IOutboxWriter outbox, Run run, string choiceId,
        DateTimeOffset occurredAtUtc, CancellationToken cancellationToken) =>
        run.Mode == RunMode.Normal && choiceId is "help" or "report"
            ? outbox.WriteAsync(new ServantRelationshipFactIntegrationEvent(
                run.Id.Value, run.PlayerId, choiceId, occurredAtUtc), cancellationToken)
            : Task.CompletedTask;

    /// <summary>Called after a confirmed transition and before the run and its outbox commit.</summary>
    internal static async Task StagePassageAsync(IOutboxWriter? outbox, Run run, Room leftRoom, Room nextRoom,
        CancellationToken cancellationToken)
    {
        if (outbox is null || run.Mode != RunMode.Normal || leftRoom.CatalogBinding?.Key != Room.HallCatalogKey
            || !nextRoom.IsPalier || run.MemoryFragments.Contains(PassageConfirmed))
            return;

        // A legacy run may already have crossed this boundary without a settlement marker.
        // Never retrofit a payout on a later pass through the Hall.
        var earlierRooms = run.Rooms.Where(room => room.Depth < nextRoom.Depth).OrderBy(room => room.Depth).ToArray();
        if (earlierRooms.Zip(earlierRooms.Skip(1))
            .Any(pair => pair.First.CatalogBinding?.Key == Room.HallCatalogKey && pair.Second.IsPalier))
            return;

        run.AddMemoryFragment(PassageConfirmed);
        var amount = HallCrackedTrayEffects.DeferredPalaceShards(run);
        if (amount > 0)
            await outbox.WriteAsync(new ServantPalierPalaceShardsIntegrationEvent(run.Id.Value, run.PlayerId, amount),
                cancellationToken);
    }
}
