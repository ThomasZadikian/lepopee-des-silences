using System.Text.Json;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Leds.GameEngine.Infrastructure.Persistence.Repositories;

public sealed class EfSpatialRunHallStore(GameEngineDbContext db, SpatialPatrolFactory? factory = null) : ISpatialRunHallStore
{
    internal static readonly JsonSerializerOptions SnapshotOptions = new(JsonSerializerDefaults.Web);

    private const string AuthorityScope = """
        FROM runs AS r
        JOIN run_rooms AS room ON room.run_id = r.id AND room.id = r.current_room_id
        WHERE r.id = @run_id
          AND r.player_id = @owner_id
          AND r.current_room_id = @room_id
          AND r.exploration_mode = @exploration_mode
          AND r.mode = @run_mode
          AND r.generator_version = @layout_version
          AND r.status = @run_status
          AND r.active_combat_id IS NULL
          AND r.pending_reward_offer_id IS NULL
          AND room.state = @room_state
          AND room.current_node_id IS NULL
        """;

    private const string AuthorityQuery = "SELECT r.id\n" + AuthorityScope
        + "\nAND room.catalog_room_key = @catalog_key";

    private const string AvailableRoomSql = "SELECT room.catalog_room_key AS \"Value\"\n" + AuthorityScope
        + "\nAND room.catalog_room_key IN (@hall_key, @palier_key)";

    private const string ExistsSql = "SELECT EXISTS (\n" + AuthorityQuery + "\n) AS \"Value\"";

    private const string ReadSql = """
        SELECT state.*
        FROM spatial_run_hall_sessions AS state
        WHERE state.run_id = @run_id AND state.room_instance_id = @room_id
          AND EXISTS (
        """ + "\n" + AuthorityQuery + "\n)";

    // The parent row lock serializes with status changes and the run repository's
    // delete/reinsert. Dependent rooms are read in this statement's snapshot, never locked
    // after the run: the aggregate writer may delete children before deleting the parent.
    private const string LockingAuthority = "WITH authority AS MATERIALIZED (\n"
        + AuthorityQuery + "\nFOR SHARE OF r\n)\n";

    private const string CreateSql = LockingAuthority + """
        INSERT INTO spatial_run_hall_sessions (run_id, room_instance_id, storage_revision, snapshot_json)
        SELECT @run_id, @room_id, @storage_revision, @snapshot_json FROM authority
        ON CONFLICT (run_id, room_instance_id) DO NOTHING
        """;

    private const string SaveSql = LockingAuthority + """
        UPDATE spatial_run_hall_sessions AS state
        SET storage_revision = @storage_revision, snapshot_json = @snapshot_json
        WHERE state.run_id = @run_id AND state.room_instance_id = @room_id
          AND state.storage_revision = @expected_storage_revision
          AND EXISTS (SELECT 1 FROM authority)
        """;

    public Task<bool> IsAvailableAsync(SpatialRunScope scope, CancellationToken cancellationToken,
        string catalogRoomKey = Room.HallCatalogKey)
    {
        ValidateScope(scope);
        return db.Database.SqlQueryRaw<bool>(ExistsSql, RoomParameters(scope, catalogRoomKey)).SingleAsync(cancellationToken);
    }

    public Task<string?> FindAvailableRoomKeyAsync(SpatialRunScope scope, CancellationToken cancellationToken)
    {
        ValidateScope(scope);
        return db.Database.SqlQueryRaw<string?>(AvailableRoomSql,
            [..ScopeParameters(scope), new NpgsqlParameter("hall_key", Room.HallCatalogKey),
                new NpgsqlParameter("palier_key", Room.PalierCatalogKey)])
            .SingleOrDefaultAsync(cancellationToken);
    }

    public ISpatialHallPreviewStore For(SpatialRunScope scope, string catalogRoomKey = Room.HallCatalogKey)
    {
        ValidateScope(scope);
        return new ScopedHallStore(db, scope, catalogRoomKey, factory ?? SpatialPatrol.Begin);
    }

    private static object[] RoomParameters(SpatialRunScope scope, string catalogRoomKey)
    {
        if (catalogRoomKey is not (Room.HallCatalogKey or Room.PalierCatalogKey))
            throw new ArgumentOutOfRangeException(nameof(catalogRoomKey));
        return [..ScopeParameters(scope), new NpgsqlParameter("catalog_key", catalogRoomKey)];
    }

    private static void ValidateScope(SpatialRunScope scope)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty)
            throw new ArgumentException("Spatial run, room and owner identities are required.", nameof(scope));
    }

    private static object[] ScopeParameters(SpatialRunScope scope) =>
        [
            new NpgsqlParameter("run_id", scope.RunId),
            new NpgsqlParameter("owner_id", scope.OwnerId),
            new NpgsqlParameter("room_id", scope.RoomId),
            new NpgsqlParameter("exploration_mode", (int)ExplorationMode.Spatial),
            new NpgsqlParameter("run_mode", nameof(RunMode.Normal)),
            new NpgsqlParameter("layout_version", Room.InfiniteWayLayout),
            new NpgsqlParameter("run_status", nameof(RunStatus.Active)),
            new NpgsqlParameter("room_state", nameof(RoomState.Active)),
        ];

    internal static SpatialPreviewSession? DecodeSnapshot(SpatialRunScope scope, SpatialRunHallSessionEntity? row)
    {
        if (row is null) return null;
        var snapshot = JsonSerializer.Deserialize<SpatialPreviewSession>(row.SnapshotJson, SnapshotOptions);
        if (row.RunId != scope.RunId || row.RoomInstanceId != scope.RoomId
            || snapshot is null || snapshot.OwnerId != scope.OwnerId || snapshot.RoomInstanceId != scope.RoomId
            || snapshot.StorageRevision != row.StorageRevision)
            throw new InvalidDataException("A Hall movement snapshot does not match its store scope.");
        return snapshot;
    }

    private sealed class ScopedHallStore(GameEngineDbContext db, SpatialRunScope scope, string catalogRoomKey, SpatialPatrolFactory begin) : ISpatialHallPreviewStore
    {
        public async Task<SpatialPreviewSession?> ReadAsync(Guid ownerId, CancellationToken cancellationToken)
        {
            if (ownerId != scope.OwnerId)
                return null;

            var row = await db.SpatialRunHallSessions.FromSqlRaw(ReadSql, RoomParameters(scope, catalogRoomKey))
                .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
            var current = DecodeSnapshot(scope, row);
            if (current is null || current.Patrol != null) return current;
            var seed = await db.Runs.AsNoTracking().Where(r => r.Id == scope.RunId && r.PlayerId == scope.OwnerId)
                .Select(r => r.Seed).SingleAsync(cancellationToken);
            return current with { Patrol = begin(seed, scope.RoomId, catalogRoomKey == Room.PalierCatalogKey) };
        }

        public async Task<bool> TryCreateAsync(SpatialPreviewSession session, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (session.OwnerId != scope.OwnerId || session.RoomInstanceId != scope.RoomId)
                return false;
            ValidateSnapshot(session);
            if (session.StorageRevision != 0)
                throw new ArgumentOutOfRangeException(nameof(session), "A new Hall has storage revision zero.");

            var inserted = await db.Database.ExecuteSqlRawAsync(CreateSql, WriteParameters(session), cancellationToken);
            return inserted == 1;
        }

        public async Task<bool> TrySaveAsync(
            SpatialPreviewSession session, long expectedStorageRevision, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(session);
            if (session.OwnerId != scope.OwnerId || session.RoomInstanceId != scope.RoomId)
                return false;
            ValidateSnapshot(session);
            if (expectedStorageRevision is < 0 or long.MaxValue)
                throw new ArgumentOutOfRangeException(nameof(expectedStorageRevision));
            if (session.StorageRevision != expectedStorageRevision + 1)
                throw new ArgumentOutOfRangeException(nameof(session), "A write must advance the storage revision by one.");

            object[] parameters =
                [..WriteParameters(session), new NpgsqlParameter("expected_storage_revision", expectedStorageRevision)];
            var updated = await db.Database.ExecuteSqlRawAsync(SaveSql, parameters, cancellationToken);
            return updated == 1;
        }

        private object[] WriteParameters(SpatialPreviewSession session) =>
            [
                ..RoomParameters(scope, catalogRoomKey),
                new NpgsqlParameter("storage_revision", session.StorageRevision),
                new NpgsqlParameter("snapshot_json", NpgsqlDbType.Jsonb)
                {
                    Value = JsonSerializer.Serialize(session, SnapshotOptions),
                },
            ];

        private static void ValidateSnapshot(SpatialPreviewSession session)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(session.LayoutKey);
            ArgumentOutOfRangeException.ThrowIfLessThan(session.GeometryRevision, 1);
            ArgumentOutOfRangeException.ThrowIfNegative(session.MovementRevision);
            ArgumentOutOfRangeException.ThrowIfNegative(session.InteractionRevision);
            ArgumentNullException.ThrowIfNull(session.Receipts);
        }
    }
}
