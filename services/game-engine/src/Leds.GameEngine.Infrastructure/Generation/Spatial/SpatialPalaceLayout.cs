using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

/// <summary>Authored points of inspection, not NPC spawns or graph events.</summary>
internal sealed class SpatialPalaceLayout(ISpatialHallPreviewLayout hall, ISpatialRunPalierLayout palier) : ISpatialPalaceLayout
{
    public SpatialPalaceRoomLayout Hall { get; } = From(hall.Hall, "hall.spatial.1", new(38, 58), new(53, 35));
    public SpatialPalaceRoomLayout Palier { get; } = From(palier.Palier, "palier.spatial.1", new(43, 55), new(55, 32));

    private static SpatialPalaceRoomLayout From(SpatialPreviewLayout layout, string key, SpatialCell first, SpatialCell second)
    {
        if (layout.Key != key || layout.GeometryRevision != 1 || first == second
            || first == layout.Entry || second == layout.Entry
            || layout.Grid.FindPath(layout.Entry, first) is null || layout.Grid.FindPath(layout.Entry, second) is null)
            throw new InvalidDataException("This Palace discovery layout requires two reachable authored landmarks.");
        const double range = 1.25;
        return new(layout, Array.AsReadOnly(new[]
        {
            new SpatialPalaceSite(SpatialPalaceLandmark.First, first, range),
            new SpatialPalaceSite(SpatialPalaceLandmark.Second, second, range),
        }));
    }
}
