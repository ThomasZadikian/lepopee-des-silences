namespace Leds.GameEngine.Domain.Runs.Spatial;

/// <summary>A cell on the local exploration plane, with zero-based column and row.</summary>
public readonly record struct SpatialCell(int Column, int Row);

/// <summary>
/// Immutable walkability mask (including any active obstacles). Spatial actions can use the
/// same mask for pathfinding, line of sight and reach, without reference to a legacy event node.
/// </summary>
public sealed class SpatialNavigationGrid
{
    // Supports the Hall's 96 x 80 at 0.25 units per cell while bounding allocations and search work.
    public const int MaximumDimension = 256;
    private const int OrthogonalCost = 10;
    private const int DiagonalCost = 14;

    private readonly bool[] _blocked;

    public SpatialNavigationGrid(int width, int height, IEnumerable<SpatialCell> blocked)
    {
        if (width is < 1 or > MaximumDimension)
            throw new ArgumentOutOfRangeException(nameof(width));
        if (height is < 1 or > MaximumDimension)
            throw new ArgumentOutOfRangeException(nameof(height));
        ArgumentNullException.ThrowIfNull(blocked);

        Width = width;
        Height = height;
        _blocked = new bool[width * height];
        foreach (var cell in blocked)
        {
            if (!Contains(cell))
                throw new ArgumentException($"Blocked cell {cell} is outside the grid.", nameof(blocked));
            _blocked[IndexOf(cell)] = true;
        }
    }

    public int Width { get; }

    public int Height { get; }

    public bool Contains(SpatialCell cell) =>
        cell.Column >= 0 && cell.Column < Width && cell.Row >= 0 && cell.Row < Height;

    public bool IsWalkable(SpatialCell cell) => Contains(cell) && !_blocked[IndexOf(cell)];

    public bool CanStep(SpatialCell from, SpatialCell to)
    {
        if (!IsWalkable(from) || !IsWalkable(to))
            return false;

        var dx = Math.Abs(from.Column - to.Column);
        var dy = Math.Abs(from.Row - to.Row);
        if (dx > 1 || dy > 1 || dx + dy == 0)
            return false;

        return dx == 0 || dy == 0
            || (IsWalkable(new(to.Column, from.Row)) && IsWalkable(new(from.Column, to.Row)));
    }

    /// <summary>
    /// Returns the ordered cell path, including both endpoints. A same-cell order is a one-cell
    /// path; invalid or unreachable orders return null. Neither endpoint is silently projected.
    /// </summary>
    public IReadOnlyList<SpatialCell>? FindPath(SpatialCell start, SpatialCell target)
    {
        if (!IsWalkable(start) || !IsWalkable(target))
            return null;
        if (start == target)
            return Array.AsReadOnly(new[] { start });

        var targetIndex = IndexOf(target);
        var startIndex = IndexOf(start);
        var scores = new int[_blocked.Length];
        var parents = new int[_blocked.Length];
        var closed = new bool[_blocked.Length];
        Array.Fill(scores, int.MaxValue);
        Array.Fill(parents, -1);

        var open = new PriorityQueue<int, (int Total, int Heuristic, int Row, int Column)>();
        scores[startIndex] = 0;
        var startHeuristic = OctileDistance(start, target);
        open.Enqueue(startIndex, (startHeuristic, startHeuristic, start.Row, start.Column));
        while (open.TryDequeue(out var currentIndex, out _))
        {
            if (closed[currentIndex])
                continue;
            if (currentIndex == targetIndex)
                return ReconstructPath(parents, targetIndex);

            closed[currentIndex] = true;
            var current = CellAt(currentIndex);
            for (var dr = -1; dr <= 1; dr++)
            for (var dc = -1; dc <= 1; dc++)
            {
                if (dc == 0 && dr == 0)
                    continue;

                var next = new SpatialCell(current.Column + dc, current.Row + dr);
                if (!CanStep(current, next))
                    continue;

                var nextIndex = IndexOf(next);
                if (closed[nextIndex])
                    continue;

                var score = scores[currentIndex] + (dc != 0 && dr != 0 ? DiagonalCost : OrthogonalCost);
                if (score >= scores[nextIndex])
                    continue;

                scores[nextIndex] = score;
                parents[nextIndex] = currentIndex;
                var heuristic = OctileDistance(next, target);
                open.Enqueue(nextIndex, (score + heuristic, heuristic, next.Row, next.Column));
            }
        }

        return null;
    }

    /// <summary>Traces a centre-to-centre segment; touching an obstructed corner blocks sight.</summary>
    public bool HasLineOfSight(SpatialCell from, SpatialCell to)
    {
        if (!IsWalkable(from) || !IsWalkable(to))
            return false;

        var dx = Math.Abs(to.Column - from.Column);
        var dy = Math.Abs(to.Row - from.Row);
        var stepColumn = Math.Sign(to.Column - from.Column);
        var stepRow = Math.Sign(to.Row - from.Row);
        var current = from;
        for (int columns = 0, rows = 0; current != to;)
        {
            // Compare the next two grid boundary hits without floating-point ties.
            var nextColumnBoundary = (1 + 2 * columns) * dy;
            var nextRowBoundary = (1 + 2 * rows) * dx;
            var crossColumn = nextColumnBoundary <= nextRowBoundary;
            var crossRow = nextRowBoundary <= nextColumnBoundary;
            var next = new SpatialCell(
                current.Column + (crossColumn ? stepColumn : 0),
                current.Row + (crossRow ? stepRow : 0));

            if (!CanStep(current, next))
                return false;

            if (crossColumn) columns++;
            if (crossRow) rows++;
            current = next;
        }

        return true;
    }

    /// <summary>Checks Euclidean reach in cell units and visibility of the interaction anchor.</summary>
    public bool IsWithinReach(SpatialCell from, SpatialCell anchor, double maxDistanceInCells)
    {
        if (!double.IsFinite(maxDistanceInCells) || maxDistanceInCells < 0
            || !Contains(from) || !Contains(anchor))
            return false;

        var dx = from.Column - anchor.Column;
        var dy = from.Row - anchor.Row;
        return dx * dx + dy * dy <= maxDistanceInCells * maxDistanceInCells
            && HasLineOfSight(from, anchor);
    }

    private int IndexOf(SpatialCell cell) => cell.Row * Width + cell.Column;

    private SpatialCell CellAt(int index) => new(index % Width, index / Width);

    private IReadOnlyList<SpatialCell> ReconstructPath(int[] parents, int target)
    {
        var path = new List<SpatialCell>();
        for (var index = target; index >= 0; index = parents[index])
            path.Add(CellAt(index));

        path.Reverse();
        return path.AsReadOnly();
    }

    private static int OctileDistance(SpatialCell from, SpatialCell to)
    {
        var dx = Math.Abs(from.Column - to.Column);
        var dy = Math.Abs(from.Row - to.Row);
        return OrthogonalCost * Math.Max(dx, dy) + (DiagonalCost - OrthogonalCost) * Math.Min(dx, dy);
    }
}
