using Leds.GameEngine.Application.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

/// <summary>Walkable footprint of the Palier floor; approaches are not enabled exits.</summary>
internal sealed class SpatialPalierLayout : ISpatialRunPalierLayout, ISpatialRunPalierArrivalPreparation
{
    public SpatialPalierLayout()
    {
        var profile = SpatialHallProfile.Load("InfiniteWay.PalierSpatial.v1", ISpatialRunPalierArrivalPreparation.LayoutKey);
        foreach (var name in new[] { "tome", "west-door", "east-door" })
        {
            if (!profile.Anchors.TryGetValue(name, out var approach) || profile.Grid.FindPath(profile.Entry, approach) is null)
                throw new InvalidDataException($"Palier spatial approach '{name}' is not reachable from the entrance.");
        }

        Palier = new(profile.Key, profile.GeometryRevision, profile.CellSize, profile.Entry, profile.Grid, MainThreshold: new(profile.Anchors["tome"], 1.25), WorldScale: profile.WorldScale);
    }

    public SpatialPreviewLayout Palier { get; }

    public SpatialPreviewSession? Prepare(SpatialRunScope arrival) =>
        arrival.OwnerId == Guid.Empty || arrival.RunId == Guid.Empty || arrival.RoomId == Guid.Empty
            ? null
            : new(arrival.OwnerId, arrival.RoomId, Palier.Key, Palier.GeometryRevision,
                StorageRevision: 0, MovementRevision: 0, Palier.Entry, null, []);
}
