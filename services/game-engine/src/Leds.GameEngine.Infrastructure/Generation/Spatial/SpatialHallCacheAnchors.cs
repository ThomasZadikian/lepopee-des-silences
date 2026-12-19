using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

/// <summary>Authored floor sockets belonging to hall.spatial.1 only; IDs are durable credit identities.</summary>
internal static class SpatialHallCacheAnchors
{
    public static IReadOnlyList<SpatialHallCacheAnchor> ForProfile(SpatialHallProfile profile)
    {
        if (profile is not { Key: "hall.spatial.1", GeometryRevision: 1 })
            throw new InvalidDataException("A new Hall geometry requires explicit validation of the shard cache sockets.");

        SpatialHallCacheAnchor[] sockets =
        [
            new("vestibule-ouest", new(34, 71)),
            new("vestibule-est", new(64, 69)),
            new("nef-ouest", new(25, 55)),
            new("nef-est", new(74, 54)),
            new("alcove-ouest", new(13, 37)),
            new("alcove-est", new(82, 37)),
            new("travee-ouest", new(35, 18)),
            new("travee-est", new(61, 17)),
        ];

        var occupied = profile.Anchors.Values.Append(profile.Entry).ToHashSet();
        if (sockets.Select(socket => socket.AnchorId).Distinct(StringComparer.Ordinal).Count() != sockets.Length
            || sockets.Select(socket => socket.Cell).Distinct().Count() != sockets.Length
            || sockets.Any(socket => occupied.Contains(socket.Cell) || profile.Grid.FindPath(profile.Entry, socket.Cell) is null))
            throw new InvalidDataException("Spatial Hall shard cache sockets must be distinct and reachable.");
        return Array.AsReadOnly(sockets);
    }
}
