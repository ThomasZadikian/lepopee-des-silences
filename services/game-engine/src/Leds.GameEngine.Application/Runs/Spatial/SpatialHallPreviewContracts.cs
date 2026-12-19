using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

// This isolated pilot does not read or write a Run or a Player profile.
public sealed record SpatialPreviewWalk(Guid MovementId, DateTimeOffset StartedAtUtc, SpatialCell[] Path);

public sealed record SpatialPreviewSession(Guid OwnerId, Guid RoomInstanceId, string LayoutKey,
    int GeometryRevision, long StorageRevision, long MovementRevision, SpatialCell StableCell,
    SpatialPreviewWalk? Walk, SpatialPreviewReceipt[] Receipts);

public sealed record SpatialPreviewOrder(Guid RequestId, Guid RoomInstanceId, long ExpectedRevision,
    int ExpectedGeometryRevision, SpatialCell? Target, Guid? StopMovementId);

public sealed record SpatialPreviewView(Guid RoomInstanceId, string LayoutKey, int GeometryRevision,
    long Revision, SpatialCell LastReachedCell, double Column, double Row, bool HasArrived,
    DateTimeOffset ServerNowUtc, SpatialPreviewWalk? Walk);

public sealed record SpatialPreviewReceipt(SpatialPreviewOrder Order, SpatialPreviewView View);

/// <summary>Atomic, owner-scoped compare-and-swap. A false result means a competing commit,
/// not a retryable database exception. The complete snapshot includes the bounded receipts.</summary>
public interface ISpatialHallPreviewStore
{
    Task<SpatialPreviewSession?> ReadAsync(Guid ownerId, CancellationToken cancellationToken);
    Task<bool> TryCreateAsync(SpatialPreviewSession session, CancellationToken cancellationToken);
    Task<bool> TrySaveAsync(SpatialPreviewSession session, long expectedStorageRevision,
        CancellationToken cancellationToken);
}

public sealed record SpatialPreviewLayout(string Key, int GeometryRevision, double CellSize,
    SpatialCell Entry, SpatialNavigationGrid Grid);

public interface ISpatialHallPreviewLayout
{
    SpatialPreviewLayout Hall { get; }
}
