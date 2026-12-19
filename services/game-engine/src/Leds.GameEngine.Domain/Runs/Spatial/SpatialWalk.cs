namespace Leds.GameEngine.Domain.Runs.Spatial;

/// <summary>
/// Visual coordinates interpolate between safe cells. Only LastReachedCell is suitable for a
/// new authoritative command, and interaction waits for HasArrived.
/// </summary>
public readonly record struct SpatialWalkProjection(
    SpatialCell LastReachedCell, double Column, double Row, bool HasArrived);

/// <summary>Deterministic, side-effect-free projection of a previously accepted path.</summary>
public sealed class SpatialWalk
{
    private readonly long[] _arrivalTicks;

    public SpatialWalk(
        SpatialNavigationGrid grid,
        IReadOnlyList<SpatialCell> cells,
        DateTimeOffset startsAt,
        double unitsPerCell,
        double unitsPerSecond)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(cells);
        if (!double.IsFinite(unitsPerCell) || unitsPerCell <= 0)
            throw new ArgumentOutOfRangeException(nameof(unitsPerCell));
        if (!double.IsFinite(unitsPerSecond) || unitsPerSecond <= 0)
            throw new ArgumentOutOfRangeException(nameof(unitsPerSecond));
        if (cells.Count == 0 || cells.Count > grid.Width * grid.Height)
            throw new ArgumentException("The path must contain a bounded set of cells.", nameof(cells));

        var path = cells.ToArray();
        if (!grid.IsWalkable(path[0]))
            throw new ArgumentException("The path starts on a blocked or invalid cell.", nameof(cells));

        StartsAtUtc = startsAt.ToUniversalTime();
        UnitsPerCell = unitsPerCell;
        UnitsPerSecond = unitsPerSecond;
        Cells = Array.AsReadOnly(path);
        _arrivalTicks = new long[path.Length];

        var ticksPerOrthogonalCell = unitsPerCell / unitsPerSecond * TimeSpan.TicksPerSecond;
        if (!double.IsFinite(ticksPerOrthogonalCell) || ticksPerOrthogonalCell < 1)
            throw new ArgumentOutOfRangeException(nameof(unitsPerSecond), "The movement rate cannot be represented.");

        var travelledCells = 0d;
        for (var index = 1; index < path.Length; index++)
        {
            var from = path[index - 1];
            var to = path[index];
            if (!grid.CanStep(from, to))
                throw new ArgumentException($"The path cannot step from {from} to {to}.", nameof(cells));

            travelledCells += from.Column != to.Column && from.Row != to.Row ? Math.Sqrt(2) : 1;
            var arrivalTicks = Math.Ceiling(travelledCells * ticksPerOrthogonalCell);
            if (!double.IsFinite(arrivalTicks) || arrivalTicks >= long.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(unitsPerSecond), "The movement duration cannot be represented.");

            _arrivalTicks[index] = (long)arrivalTicks;
            if (_arrivalTicks[index] <= _arrivalTicks[index - 1])
                throw new ArgumentOutOfRangeException(nameof(unitsPerSecond), "The movement duration lacks sufficient precision.");
        }
    }

    public DateTimeOffset StartsAtUtc { get; }

    public IReadOnlyList<SpatialCell> Cells { get; }

    public double UnitsPerCell { get; }

    public double UnitsPerSecond { get; }

    public TimeSpan Duration => TimeSpan.FromTicks(_arrivalTicks[^1]);

    public SpatialWalkProjection Project(DateTimeOffset now)
    {
        var elapsed = Math.Max(0, (now - StartsAtUtc).Ticks);
        if (elapsed >= _arrivalTicks[^1])
        {
            var end = Cells[^1];
            return new(end, end.Column, end.Row, true);
        }

        var index = Array.BinarySearch(_arrivalTicks, elapsed);
        if (index < 0)
            index = ~index - 1;

        var from = Cells[index];
        var to = Cells[index + 1];
        var progress = (double)(elapsed - _arrivalTicks[index])
            / (_arrivalTicks[index + 1] - _arrivalTicks[index]);
        return new(from,
            from.Column + (to.Column - from.Column) * progress,
            from.Row + (to.Row - from.Row) * progress,
            false);
    }
}
