using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using TacticalEncounter = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialRunHallEncounter(
    string Id, string EnemyKey, string DisplayName, SpatialCell ApproachCell, double Range, bool Enabled);

public sealed record SpatialRunHallEncounters(IReadOnlyCollection<SpatialRunHallEncounter> Encounters);

/// <summary>Advertises the authored site only for an available Hall and an active resident in Catalog.
/// Inspecting the site is a read. It does not start combat or resolve a node.</summary>
public sealed class SpatialRunHallEncounterPreview(
    ISpatialRunHallStore store, ISpatialHallPreviewLayout layout, ICatalogContentGateway catalog)
{
    internal const string WatcherSite = "veilleur-tapis";

    public async Task<SpatialRunHallEncounters?> ReadAsync(SpatialRunScope scope, CancellationToken cancellationToken)
    {
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty
            || !await store.IsAvailableAsync(scope, cancellationToken))
            return null;

        var site = layout.Hall.Watcher;
        if (site is null)
            return new([]);

        var resident = await ReadWatcherAsync(catalog, cancellationToken);
        return resident is null ? new([]) : new([
            new(WatcherSite, resident.Key, resident.DisplayName, site.Anchor, site.RangeInWorldUnits, Enabled: false),
        ]);
    }

    internal static async Task<CatalogEnemyDefinition?> ReadWatcherAsync(
        ICatalogContentGateway catalog, CancellationToken cancellationToken)
    {
        var definitions = await catalog.ListActiveEnemyDefinitionsAsync(cancellationToken);
        return definitions.FirstOrDefault(definition => definition.Key == TacticalEncounter.WatcherKey
            && definition.BoundRoomKeys?.Contains(Room.HallCatalogKey, StringComparer.OrdinalIgnoreCase) == true
            && !string.IsNullOrWhiteSpace(definition.DisplayName));
    }
}
