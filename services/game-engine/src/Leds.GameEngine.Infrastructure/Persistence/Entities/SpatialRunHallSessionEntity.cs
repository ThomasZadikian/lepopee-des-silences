namespace Leds.GameEngine.Infrastructure.Persistence.Entities;

/// <summary>Room-local movement state kept outside the aggregate's replacement writes.</summary>
public sealed class SpatialRunHallSessionEntity
{
    public Guid RunId { get; set; }
    public Guid RoomInstanceId { get; set; }
    public long StorageRevision { get; set; }
    public string SnapshotJson { get; set; } = string.Empty;
}
