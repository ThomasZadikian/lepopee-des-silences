using FluentAssertions;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialWalkTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 19, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ProjectionUsesDistanceAndRetainsLastEntirelyReachedCell()
    {
        var grid = new SpatialNavigationGrid(3, 2, []);
        SpatialCell[] cells = [new(0, 0), new(1, 0), new(2, 1)];
        var walk = new SpatialWalk(grid, cells, Start, unitsPerCell: 0.25, unitsPerSecond: 1);

        walk.Project(Start.AddSeconds(-1)).Should().Be(new SpatialWalkProjection(new(0, 0), 0, 0, false));
        var halfFirstSegment = walk.Project(Start.AddMilliseconds(125));
        halfFirstSegment.Should().Be(new SpatialWalkProjection(new(0, 0), 0.5, 0, false));
        walk.Project(Start.AddMilliseconds(250)).Should().Be(new SpatialWalkProjection(new(1, 0), 1, 0, false));
        var duringDiagonal = walk.Project(Start.AddMilliseconds(425));
        duringDiagonal.LastReachedCell.Should().Be(new SpatialCell(1, 0));
        duringDiagonal.Column.Should().BeApproximately(1 + 0.7 / Math.Sqrt(2), 1e-6);
        duringDiagonal.Row.Should().BeApproximately(0.7 / Math.Sqrt(2), 1e-6);
        walk.Duration.TotalMilliseconds.Should().BeApproximately(250 + 250 * Math.Sqrt(2), 0.001);
        walk.Project(Start.Add(walk.Duration)).Should().Be(new SpatialWalkProjection(new(2, 1), 2, 1, true));
        walk.Project(Start.AddSeconds(5)).Should().Be(new SpatialWalkProjection(new(2, 1), 2, 1, true));
    }

    [Fact]
    public void NoOpWalkIsImmediatelyArrived()
    {
        var grid = new SpatialNavigationGrid(3, 2, []);
        var walk = new SpatialWalk(grid, [new(1, 1)], Start, 0.25, 3);

        walk.Duration.Should().Be(TimeSpan.Zero);
        walk.Project(Start).Should().Be(new SpatialWalkProjection(new(1, 1), 1, 1, true));
    }

    [Fact]
    public void IllegalWalksAndInvalidRatesAreRejected()
    {
        var grid = new SpatialNavigationGrid(3, 2, [new(1, 0)]);
        var crossing = () => new SpatialWalk(grid, [new(0, 0), new(1, 1)], Start, 0.25, 3);
        var empty = () => new SpatialWalk(grid, [], Start, 0.25, 3);
        var invalidRate = () => new SpatialWalk(grid, [new(0, 0)], Start, 0.25, double.NaN);
        var invalidUnit = () => new SpatialWalk(grid, [new(0, 0)], Start, 0, 3);

        crossing.Should().Throw<ArgumentException>();
        empty.Should().Throw<ArgumentException>();
        invalidRate.Should().Throw<ArgumentOutOfRangeException>();
        invalidUnit.Should().Throw<ArgumentOutOfRangeException>();
    }
}
