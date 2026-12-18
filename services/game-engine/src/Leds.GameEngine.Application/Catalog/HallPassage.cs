using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Catalog;

public static class HallPassage
{
    public static CatalogRoomDefinition? FindPalier(CatalogRoomDefinition hall,
        IReadOnlyCollection<CatalogRoomDefinition> definitions, int destinationDepth)
    {
        if (hall.Key != Room.HallCatalogKey
            || !hall.ReachableRoomKeys.Contains(Room.PalierCatalogKey, StringComparer.OrdinalIgnoreCase))
            return null;

        return definitions.FirstOrDefault(room => room.Key == Room.PalierCatalogKey
            && room.MinDepth <= destinationDepth && destinationDepth <= room.MaxDepth);
    }

    // Already generated Hall doors may still store the former fallback to the Hall.
    // Replace only that placeholder, never an intentional secondary return.
    public static CatalogRoomDefinition ResolveRecordedDestination(Run run, MapNode exit, CatalogRoomDefinition destination,
        IReadOnlyCollection<CatalogRoomDefinition> definitions)
        => run.Mode == RunMode.Normal && run.GeneratorVersion == Room.InfiniteWayLayout
            && run.CurrentRoom.IsHallMainExit(exit) && destination.Key == Room.HallCatalogKey
                ? FindPalier(destination, definitions, run.CurrentDepth + 1) ?? destination
                : destination;
}
