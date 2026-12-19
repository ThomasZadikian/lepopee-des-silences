using System.Text.Json;
using Leds.GameEngine.Application.Runs.Spatial;
using Microsoft.EntityFrameworkCore;

namespace Leds.GameEngine.Infrastructure.Persistence.Repositories;

public sealed class EfSpatialHallPreviewStore(GameEngineDbContext db) : ISpatialHallPreviewStore
{
    private static readonly JsonSerializerOptions SnapshotOptions = new(JsonSerializerDefaults.Web);

    public async Task<SpatialPreviewSession?> ReadAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        RequireIdentity(ownerId, nameof(ownerId));
        var row = await db.SpatialHallPreviewSessions.AsNoTracking()
            .SingleOrDefaultAsync(session => session.OwnerId == ownerId, cancellationToken);
        if (row is null)
            return null;

        var session = JsonSerializer.Deserialize<SpatialPreviewSession>(row.SnapshotJson, SnapshotOptions);
        if (session is null || session.OwnerId != row.OwnerId || session.RoomInstanceId != row.RoomInstanceId
            || session.StorageRevision != row.StorageRevision)
            throw new InvalidDataException("A Hall spatial preview snapshot does not match its store row.");

        return session;
    }

    public async Task<bool> TryCreateAsync(SpatialPreviewSession session, CancellationToken cancellationToken)
    {
        ValidateSnapshot(session);
        if (session.StorageRevision != 0)
            throw new ArgumentOutOfRangeException(nameof(session), "A new preview has storage revision zero.");

        var payload = JsonSerializer.Serialize(session, SnapshotOptions);
        // ON CONFLICT targets only the owner PK. Database faults unrelated to a competing
        // creation still propagate; the insert does not flush other tracked EF changes.
        var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO spatial_hall_preview_sessions
                (owner_id, room_instance_id, storage_revision, snapshot_json)
            VALUES ({session.OwnerId}, {session.RoomInstanceId}, {session.StorageRevision}, CAST({payload} AS jsonb))
            ON CONFLICT (owner_id) DO NOTHING
            """, cancellationToken);
        return inserted == 1;
    }

    public async Task<bool> TrySaveAsync(
        SpatialPreviewSession session, long expectedStorageRevision, CancellationToken cancellationToken)
    {
        ValidateSnapshot(session);
        if (expectedStorageRevision is < 0 or long.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(expectedStorageRevision));
        if (session.StorageRevision != expectedStorageRevision + 1)
            throw new ArgumentOutOfRangeException(nameof(session), "A write must advance the storage revision by one.");

        var payload = JsonSerializer.Serialize(session, SnapshotOptions);
        // The entire state including receipts commits in the same SQL compare-and-swap.
        var updated = await db.SpatialHallPreviewSessions
            .Where(current => current.OwnerId == session.OwnerId
                && current.RoomInstanceId == session.RoomInstanceId
                && current.StorageRevision == expectedStorageRevision)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(current => current.StorageRevision, session.StorageRevision)
                .SetProperty(current => current.SnapshotJson, payload), cancellationToken);
        return updated == 1;
    }

    private static void ValidateSnapshot(SpatialPreviewSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        RequireIdentity(session.OwnerId, nameof(session.OwnerId));
        RequireIdentity(session.RoomInstanceId, nameof(session.RoomInstanceId));
        ArgumentException.ThrowIfNullOrWhiteSpace(session.LayoutKey);
        ArgumentOutOfRangeException.ThrowIfLessThan(session.GeometryRevision, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(session.MovementRevision);
        ArgumentNullException.ThrowIfNull(session.Receipts);
    }

    private static void RequireIdentity(Guid id, string parameter)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("A preview identity cannot be empty.", parameter);
    }
}
