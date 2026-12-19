using Leds.GameEngine.Application.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

internal sealed class SpatialHallPreviewLayout : ISpatialHallPreviewLayout
{
    public SpatialHallPreviewLayout()
    {
        var profile = SpatialHallProfile.Load();
        Hall = new SpatialPreviewLayout(profile.Key, profile.GeometryRevision, profile.CellSize,
            profile.Entry, profile.Grid);
    }

    public SpatialPreviewLayout Hall { get; }
}
