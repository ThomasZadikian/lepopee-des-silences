namespace Leds.GameEngine.Infrastructure.Persistence.Entities;

/// <summary>One isolated spatial test session per owner, independent of the run aggregate.</summary>
public sealed class SpatialHallPreviewSessionEntity
{
    public Guid OwnerId { get; set; }
    public Guid RoomInstanceId { get; set; }
    public long StorageRevision { get; set; }
    public string SnapshotJson { get; set; } = string.Empty;
}
