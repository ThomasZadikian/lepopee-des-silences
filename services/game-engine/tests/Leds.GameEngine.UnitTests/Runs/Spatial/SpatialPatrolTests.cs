using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public class SpatialPatrolTests
{
    private static readonly SpatialPreviewLayout Hall = new("test", 1, .25, new(0,0),
        new SpatialNavigationGrid(96,80, []), WorldScale: 1.5);
    private static readonly SpatialCell[] Path = [new(10,10),new(11,10),new(12,11),new(13,11)];

    [Fact]
    public void Count_only_reached_steps_and_protect_safe_areas()
    {
        var clock = new SpatialPatrol("hostile", 1, 0, 0, 2);
        Assert.Equal(3, clock.StopAt(Path, Hall));
        Assert.Equal(-1, clock.StopAt(Path, Hall with { Entry = Path[2] }));
        var walk = new SpatialPreviewWalk(Guid.NewGuid(), DateTimeOffset.UtcNow, Path);
        var stopped = clock.Travelled(walk, Path[1], Hall);
        Assert.Equal(.75, stopped.Distance);
        Assert.Equal(2, stopped.StopAt(Path[1..], Hall));
        Assert.Equal(-1, stopped.Consumed(Guid.NewGuid()).StopAt(Path, Hall));
    }

    [Fact]
    public void Same_room_restores_same_threshold_and_finite_budget()
    {
        var id = Guid.NewGuid();
        var clock = SpatialPatrol.Begin("test", id, false);
        Assert.Equal(clock, SpatialPatrol.Begin("test", id, false));
        Assert.InRange(clock.Limit,3,5);
        Assert.InRange(SpatialPatrol.Begin("test",id,true).Limit,2,4);
        Assert.InRange(clock.Threshold,20,110);
        Assert.Equal(5, Enumerable.Range(0,5).Select(SpatialPatrol.Site).Distinct().Count());
    }
}
