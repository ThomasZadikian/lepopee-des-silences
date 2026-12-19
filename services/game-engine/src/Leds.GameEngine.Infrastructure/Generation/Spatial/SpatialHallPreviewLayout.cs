using Leds.GameEngine.Application.Runs.Spatial;

namespace Leds.GameEngine.Infrastructure.Generation.Spatial;

internal sealed class SpatialHallPreviewLayout : ISpatialHallPreviewLayout
{
    public SpatialHallPreviewLayout()
    {
        var profile = SpatialHallProfile.Load();
        Hall = new SpatialPreviewLayout(profile.Key, profile.GeometryRevision, profile.CellSize,
            profile.Entry, profile.Grid,
            profile.Anchors.TryGetValue("servant", out var servant) ? new(servant, 1.25) : null,
            profile.Anchors.TryGetValue("console", out var console) ? new(console, .75) : null,
            profile.Anchors.TryGetValue("watcher", out var watcher) ? new(watcher, 1.25) : null,
            profile.Anchors.TryGetValue("campfire", out var fire) ? new(fire, 1.25) : null);
    }

    public SpatialPreviewLayout Hall { get; }
}
