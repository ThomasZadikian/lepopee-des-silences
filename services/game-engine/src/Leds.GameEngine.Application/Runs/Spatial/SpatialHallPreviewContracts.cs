using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.Application.Runs.Spatial;

// This isolated pilot does not read or write a Run or a Player profile.
public sealed record SpatialPreviewWalk(Guid MovementId, DateTimeOffset StartedAtUtc, SpatialCell[] Path, double Speed = 3);

public sealed record SpatialPreviewSession(Guid OwnerId, Guid RoomInstanceId, string LayoutKey,
    int GeometryRevision, long StorageRevision, long MovementRevision, SpatialCell StableCell,
    SpatialPreviewWalk? Walk, SpatialPreviewReceipt[] Receipts,
    string BroochStage = SpatialBroochStages.Unoffered, long InteractionRevision = 0,
    SpatialPreviewInteractionReceipt[]? InteractionReceipts = null, SpatialPatrol? Patrol = null);

public sealed record SpatialPreviewOrder(Guid RequestId, Guid RoomInstanceId, long ExpectedRevision,
    int ExpectedGeometryRevision, SpatialCell? Target, Guid? StopMovementId, bool Sprint = false);

public sealed record SpatialPreviewView(Guid RoomInstanceId, string LayoutKey, int GeometryRevision,
    long Revision, SpatialCell LastReachedCell, double Column, double Row, bool HasArrived,
    DateTimeOffset ServerNowUtc, SpatialPreviewWalk? Walk,
    string BroochStage = SpatialBroochStages.Unoffered, long InteractionRevision = 0, bool Ambush = false, int? PatrolsRemaining = null);

public sealed record SpatialPreviewReceipt(SpatialPreviewOrder Order, SpatialPreviewView View);

public static class SpatialBroochStages
{
    public const string Unoffered = "unoffered";
    public const string Looking = "looking";
    public const string Found = "found";
    public const string Returned = "returned";
    public const string Declined = "declined";
}

public sealed record SpatialPreviewInteractionOrder(Guid RequestId, Guid RoomInstanceId,
    long ExpectedRevision, int ExpectedGeometryRevision, long ExpectedInteractionRevision, string Action);

public sealed record SpatialPreviewInteractionReceipt(SpatialPreviewInteractionOrder Order, SpatialPreviewView View);

/// <summary>Atomic, owner-scoped compare-and-swap. A false result means a competing commit,
/// not a retryable database exception. The complete snapshot includes the bounded receipts.</summary>
public interface ISpatialHallPreviewStore
{
    Task<SpatialPreviewSession?> ReadAsync(Guid ownerId, CancellationToken cancellationToken);
    Task<bool> TryCreateAsync(SpatialPreviewSession session, CancellationToken cancellationToken);
    Task<bool> TrySaveAsync(SpatialPreviewSession session, long expectedStorageRevision,
        CancellationToken cancellationToken);
}

public sealed record SpatialPreviewSite(SpatialCell Anchor, double RangeInWorldUnits);

public sealed record SpatialPreviewLayout(string Key, int GeometryRevision, double CellSize,
    SpatialCell Entry, SpatialNavigationGrid Grid,
    SpatialPreviewSite? BroochServant = null, SpatialPreviewSite? BroochConsole = null,
    SpatialPreviewSite? Watcher = null, SpatialPreviewSite? Campfire = null,
    SpatialPreviewSite? Register = null, SpatialPreviewSite? GatePost = null, SpatialPreviewSite? MainThreshold = null,
    SpatialPreviewSite? CrackedTrayServant = null, IReadOnlyList<SpatialHallCacheAnchor>? CacheAnchors = null,
    SpatialPreviewSite? Merchant = null, double WorldScale = 1);

public interface ISpatialHallPreviewLayout
{
    SpatialPreviewLayout Hall { get; }
}
