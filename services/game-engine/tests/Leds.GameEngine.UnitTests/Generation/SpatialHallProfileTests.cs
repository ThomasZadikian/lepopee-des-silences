using FluentAssertions;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Generation.Spatial;

namespace Leds.GameEngine.UnitTests.Generation;

public sealed class SpatialHallProfileTests
{
    [Fact]
    public void Embedded_Hall_profile_has_the_client_dimensions_and_mutually_accessible_authored_landmarks()
    {
        var profile = SpatialHallProfile.Load();
        profile.Key.Should().Be("hall.spatial.1");
        profile.CellSize.Should().Be(.25);
        profile.GeometryRevision.Should().Be(1);
        profile.OriginX.Should().Be(-12);
        profile.OriginZ.Should().Be(-10);
        profile.Grid.Width.Should().Be(96);
        profile.Grid.Height.Should().Be(80);
        profile.Entry.Should().Be(new SpatialCell(48, 75));

        var sites = profile.Anchors.Values.Prepend(profile.Entry).ToArray();
        profile.Anchors.Keys.Should().BeEquivalentTo("merchant", "west-gallery", "east-gallery",
            "register", "gate-post", "threshold", "servant", "console", "campfire", "watcher");
        sites.Should().OnlyHaveUniqueItems();
        profile.Anchors["servant"].Should().Be(new SpatialCell(33, 62));
        profile.Anchors["console"].Should().Be(new SpatialCell(65, 28));
        profile.Anchors["watcher"].Should().Be(new SpatialCell(60, 38));
        profile.Anchors["campfire"].Should().Be(new SpatialCell(21, 44));
        profile.Anchors["register"].Should().Be(new SpatialCell(20, 27));
        profile.Anchors["gate-post"].Should().Be(new SpatialCell(48, 24));
        foreach (var first in sites)
        foreach (var last in sites)
        {
            var route = profile.Grid.FindPath(first, last);
            route.Should().NotBeNull();
            route![0].Should().Be(first);
            route[^1].Should().Be(last);
        }
    }

    [Fact]
    public void Both_galleries_are_connected_around_but_not_through_the_staircase()
    {
        var profile = SpatialHallProfile.Load();
        var west = profile.Anchors["west-gallery"];
        var east = profile.Anchors["east-gallery"];
        profile.Grid.HasLineOfSight(west, east).Should().BeFalse();
        var path = profile.Grid.FindPath(west, east);
        path.Should().NotBeNull();
        path!.Max(point => point.Row).Should().BeGreaterThan(west.Row);
        path[^1].Should().Be(east);
    }
}
