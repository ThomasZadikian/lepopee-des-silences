namespace Leds.GameEngine.Domain.Runs.Spatial;

public enum SpatialMovementResult
{
    Accepted,
    Unchanged,
    InvalidMovementId,
    StaleRevision,
    StaleGeometry,
    Unreachable,
    ObsoleteStop,
}

public readonly record struct SpatialMovementDecision(SpatialMovementResult Result, SpatialMovementState State);

/// <summary>Movement of one already-authorized room instance. Its caller owns identity,
/// transactions, request receipts and persistence; reading a position never mutates the room.</summary>
public sealed class SpatialMovementState
{
    private SpatialMovementState(SpatialNavigationGrid grid, int geometryRevision, long revision,
        double cellSize, double speed, SpatialCell stableCell, Guid? movementId, SpatialWalk? activeWalk)
    {
        Grid = grid;
        GeometryRevision = geometryRevision;
        Revision = revision;
        CellSize = cellSize;
        Speed = speed;
        StableCell = stableCell;
        MovementId = movementId;
        ActiveWalk = activeWalk;
    }

    private SpatialNavigationGrid Grid { get; }
    public int GeometryRevision { get; }
    public long Revision { get; }
    public double CellSize { get; }
    public double Speed { get; }
    public SpatialCell StableCell { get; }
    public Guid? MovementId { get; }
    public SpatialWalk? ActiveWalk { get; }

    public static SpatialMovementState At(SpatialNavigationGrid grid, SpatialCell entry, int geometryRevision,
        double cellSize, double speed, long revision = 0)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (!grid.IsWalkable(entry))
            throw new ArgumentException("The exploration entry must be walkable.", nameof(entry));
        if (geometryRevision < 1)
            throw new ArgumentOutOfRangeException(nameof(geometryRevision));
        if (revision < 0)
            throw new ArgumentOutOfRangeException(nameof(revision));

        // Use the same representability checks for initial state and accepted walks.
        _ = new SpatialWalk(grid, [entry], DateTimeOffset.UnixEpoch, cellSize, speed);
        return new(grid, geometryRevision, revision, cellSize, speed, entry, null, null);
    }

    public static SpatialMovementState Restore(SpatialNavigationGrid grid, SpatialCell stableCell,
        int geometryRevision, double cellSize, double speed, long revision, Guid movementId,
        IReadOnlyList<SpatialCell> path, DateTimeOffset startedAtUtc)
    {
        var idle = At(grid, stableCell, geometryRevision, cellSize, speed, revision);
        if (movementId == Guid.Empty)
            throw new ArgumentException("An active movement requires an identifier.", nameof(movementId));
        ArgumentNullException.ThrowIfNull(path);
        if (path.Count < 2 || path[0] != stableCell)
            throw new ArgumentException("The saved movement must start at the stored cell.", nameof(path));
        var walk = new SpatialWalk(idle.Grid, path, startedAtUtc, cellSize, speed);
        return new(idle.Grid, geometryRevision, revision, cellSize, speed, stableCell, movementId, walk);
    }

    public SpatialWalkProjection Project(DateTimeOffset now) =>
        ActiveWalk?.Project(now) ?? new(StableCell, StableCell.Column, StableCell.Row, true);

    public SpatialMovementDecision Move(SpatialCell target, Guid newMovementId, DateTimeOffset now,
        long expectedRevision, int expectedGeometryRevision)
    {
        if (expectedGeometryRevision != GeometryRevision)
            return Stay(SpatialMovementResult.StaleGeometry);
        if (expectedRevision != Revision)
            return Stay(SpatialMovementResult.StaleRevision);
        if (newMovementId == Guid.Empty || newMovementId == MovementId)
            return Stay(SpatialMovementResult.InvalidMovementId);

        var current = Project(now).LastReachedCell;
        var path = Grid.FindPath(current, target);
        if (path is null)
            return Stay(SpatialMovementResult.Unreachable);

        if (path.Count == 1)
        {
            if (ActiveWalk is null)
                return Stay(SpatialMovementResult.Unchanged);
            return Settle(current);
        }
        var walk = new SpatialWalk(Grid, path, now, CellSize, Speed);
        return new(SpatialMovementResult.Accepted,
            new(Grid, GeometryRevision, checked(Revision + 1), CellSize, Speed, current, newMovementId, walk));
    }

    public SpatialMovementDecision Stop(Guid movementId, DateTimeOffset now, long expectedRevision,
        int expectedGeometryRevision)
    {
        if (expectedGeometryRevision != GeometryRevision)
            return Stay(SpatialMovementResult.StaleGeometry);
        // A trailing cancel from a replaced request must not stop the newest movement.
        if (MovementId != movementId)
            return Stay(SpatialMovementResult.ObsoleteStop);
        if (expectedRevision != Revision)
            return Stay(SpatialMovementResult.StaleRevision);
        return Settle(Project(now).LastReachedCell);
    }

    private SpatialMovementDecision Settle(SpatialCell cell) =>
        new(SpatialMovementResult.Accepted,
            new(Grid, GeometryRevision, checked(Revision + 1), CellSize, Speed, cell, null, null));

    private SpatialMovementDecision Stay(SpatialMovementResult result) => new(result, this);
}
