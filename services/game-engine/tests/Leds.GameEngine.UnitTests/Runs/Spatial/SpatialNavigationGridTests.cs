using FluentAssertions;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialNavigationGridTests
{
    [Fact]
    public void OpenGridUsesTheLeastCostOfOrthogonalAndDiagonalSteps()
    {
        var grid = new SpatialNavigationGrid(6, 6, []);
        var path = grid.FindPath(new(0, 0), new(5, 3));

        path.Should().NotBeNull().And.HaveCount(6);
        path![0].Should().Be(new SpatialCell(0, 0));
        path[^1].Should().Be(new SpatialCell(5, 3));
        CostOf(path).Should().Be(62);
    }

    [Fact]
    public void WallForcesARealDetourInBothDirections()
    {
        var obstacle = Enumerable.Range(0, 4).Select(row => new SpatialCell(3, row));
        var grid = new SpatialNavigationGrid(7, 5, obstacle);
        var left = new SpatialCell(1, 1);
        var right = new SpatialCell(5, 1);

        var path = grid.FindPath(left, right);
        var reverse = grid.FindPath(right, left);
        path.Should().NotBeNull().And.Contain(new SpatialCell(3, 4));
        reverse.Should().NotBeNull().And.Contain(new SpatialCell(3, 4));
        CostOf(path!).Should().Be(88);
        CostOf(reverse!).Should().Be(88);
        path!.Zip(path.Skip(1)).Should().OnlyContain(step => grid.CanStep(step.First, step.Second));
    }

    [Fact]
    public void TieWithEqualCostAndHeuristicUsesRowThenColumn()
    {
        var blocked = new SpatialCell[] { new(1, 1) };
        var grid = new SpatialNavigationGrid(3, 3, blocked);
        SpatialCell[] expected = [new(0, 1), new(0, 0), new(1, 0), new(2, 0), new(2, 1)];

        for (var search = 0; search < 4; search++)
            grid.FindPath(new(0, 1), new(2, 1)).Should().Equal(expected);
        grid.FindPath(new(1, 0), new(1, 2)).Should().Equal(
            new SpatialCell(1, 0), new SpatialCell(0, 0), new SpatialCell(0, 1),
            new SpatialCell(0, 2), new SpatialCell(1, 2));
    }

    [Fact]
    public void DiagonalCannotCrossAnObstructedCorner()
    {
        var grid = new SpatialNavigationGrid(3, 2, [new(1, 0)]);

        grid.CanStep(new(0, 0), new(1, 1)).Should().BeFalse();
        grid.FindPath(new(0, 0), new(1, 1)).Should().Equal(
            new SpatialCell(0, 0), new SpatialCell(0, 1), new SpatialCell(1, 1));
        grid.HasLineOfSight(new(0, 0), new(1, 1)).Should().BeFalse();
        grid.HasLineOfSight(new(1, 1), new(0, 0)).Should().BeFalse();
    }

    [Fact]
    public void BlockedOutsideAndUnreachableCellsHaveNoPath()
    {
        var grid = new SpatialNavigationGrid(3, 2, [new(1, 0), new(1, 1)]);

        grid.FindPath(new(-1, 0), new(0, 1)).Should().BeNull();
        grid.FindPath(new(0, 1), new(3, 1)).Should().BeNull();
        grid.FindPath(new(1, 0), new(1, 0)).Should().BeNull();
        grid.FindPath(new(0, 1), new(1, 0)).Should().BeNull();
        grid.FindPath(new(0, 1), new(2, 1)).Should().BeNull();
        grid.CanStep(new(0, 0), new(2, 1)).Should().BeFalse();
    }

    [Fact]
    public void SameOpenCellProducesAStationaryPathAndTheMaskIsOwnedByTheGrid()
    {
        var blocked = new List<SpatialCell> { new(2, 3) };
        var grid = new SpatialNavigationGrid(96, 80, blocked);
        blocked.Clear();

        grid.IsWalkable(new(2, 3)).Should().BeFalse();
        grid.FindPath(new(0, 0), new(0, 0)).Should().Equal(new SpatialCell(0, 0));
        grid.FindPath(new(95, 79), new(95, 79)).Should().Equal(new SpatialCell(95, 79));
    }

    [Fact]
    public void InvalidDimensionsOrBlockedCoordinatesRejectTheManifest()
    {
        var badSize = () => new SpatialNavigationGrid(int.MaxValue, 80, []);
        var empty = () => new SpatialNavigationGrid(0, 80, []);
        var badMask = () => new SpatialNavigationGrid(3, 3, [new(0, 3)]);
        badSize.Should().Throw<ArgumentOutOfRangeException>();
        empty.Should().Throw<ArgumentOutOfRangeException>();
        badMask.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReachRequiresBothEuclideanRangeAndNoOccludingCell()
    {
        var wall = new SpatialNavigationGrid(6, 4, [new(2, 1)]);
        var open = new SpatialNavigationGrid(6, 4, []);

        wall.IsWithinReach(new(0, 0), new(4, 2), 5).Should().BeFalse();
        wall.IsWithinReach(new(4, 2), new(0, 0), 5).Should().BeFalse();
        open.IsWithinReach(new(0, 0), new(4, 2), 4).Should().BeFalse();
        open.IsWithinReach(new(0, 0), new(4, 2), 5).Should().BeTrue();
        open.IsWithinReach(new(2, 2), new(2, 2), 0).Should().BeTrue();
        open.IsWithinReach(new(2, 2), new(2, 3), double.NaN).Should().BeFalse();
    }

    private static int CostOf(IReadOnlyList<SpatialCell> path) =>
        path.Zip(path.Skip(1)).Sum(step =>
            step.First.Column == step.Second.Column || step.First.Row == step.Second.Row ? 10 : 14);
}
