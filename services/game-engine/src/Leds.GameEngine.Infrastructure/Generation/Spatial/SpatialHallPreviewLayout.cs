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
            profile.Anchors.TryGetValue("campfire", out var fire) ? new(fire, 1.25) : null,
            profile.Anchors.TryGetValue("register", out var register) ? new(register, 1.25) : null,
            profile.Anchors.TryGetValue("gate-post", out var post) ? new(post, 1.25) : null,
            profile.Anchors.TryGetValue("threshold", out var threshold) ? new(threshold, 1.25) : null,
            // Same physical Servante position as the art. The authored encounter never reads pilot quest state.
            CrackedTrayServant: profile.Anchors.TryGetValue("servant", out var crackedTray) ? new(crackedTray, 1.25) : null,
            CacheAnchors: SpatialHallCacheAnchors.ForProfile(profile),
            Merchant: profile.Anchors.TryGetValue("merchant", out var merchant) ? new(merchant, 1.25) : null, WorldScale: profile.WorldScale);
    }

    public SpatialPreviewLayout Hall { get; }
}
