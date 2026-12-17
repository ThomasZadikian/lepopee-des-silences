using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

public sealed record HallEncounterPreview(Guid NodeId, string EnemyKey, string DisplayName, string Rarity);

public interface IHallEncounterPreviewProvider
{
    Task<IReadOnlyCollection<HallEncounterPreview>> GetPreviewsAsync(Run run, CancellationToken cancellationToken);
}

/// <summary>One deterministic Butler row per visit, shared by the map and combat creation.</summary>
public static class HallEncounterPlacement
{
    public static bool IsButlerRow(Run run, Room room, int row)
    {
        if (!room.IsEntranceHall) return false;
        var optionalRows = room.Nodes.Where(node => node.EventType is NodeEventType.Merchant or NodeEventType.Rest)
            .Select(node => node.Row).ToHashSet();
        // Keep the intended encounter on a combat row everyone traverses.
        var rows = room.Nodes.Where(node => node.EventType == NodeEventType.Combat && node.Row is >= 1 and <= 3 && !optionalRows.Contains(node.Row))
            .Select(node => node.Row).Distinct().Order().ToArray();
        if (rows.Length == 0) return false;
        var roll = DeterministicSampler.NextUnitInterval(run.Seed, run.Id.Value, room.Id.Value, 3100);
        return row == rows[Math.Min(rows.Length - 1, (int)(roll * rows.Length))];
    }
}
