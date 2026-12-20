using System.Data;
using System.Text.Json;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.GameEngine.Infrastructure.Persistence.Repositories;

internal sealed record SpatialHallDepartureWriteScope(SpatialRunScope Source, Guid DestinationRoomId);

public sealed class EfSpatialRunHallDepartureTransaction(GameEngineDbContext db, IRunRepository runs)
    : ISpatialRunHallDepartureTransaction
{
    private static readonly JsonSerializerOptions SnapshotOptions = new(JsonSerializerDefaults.Web);

    public async Task<SpatialHallDepartureResult?> ExecuteAsync(SpatialRunScope scope,
        Func<Run, CancellationToken, Task<SpatialHallDepartureCommit>> prepare, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(prepare);
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty)
            return null;
        if (db.Database.CurrentTransaction is not null || db.SpatialCombatWriteScope is not null
            || db.SpatialHallDepartureScope is not null || db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("The Hall departure must own the transaction and its writes.");
        db.ChangeTracker.Clear();

        for (var attempt = 1; ; attempt++)
        {
            var callbackStarted = false;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                // The old room is included only so an authenticated owner can replay its exact departure
                // receipt. Mutating still requires a current-Hall source and a newly applied receipt.
                var locked = await db.Database.SqlQuery<Guid>($"""
                    SELECT r.id AS "Value"
                    FROM runs AS r
                    JOIN run_rooms AS source ON source.run_id = r.id AND source.id = {scope.RoomId}
                    WHERE r.id = {scope.RunId} AND r.player_id = {scope.OwnerId}
                      AND r.exploration_mode = {(int)ExplorationMode.Spatial} AND r.mode = {nameof(RunMode.Normal)}
                      AND r.generator_version = {Room.InfiniteWayLayout} AND source.catalog_room_key = {Room.HallCatalogKey}
                    FOR UPDATE OF r
                    """).ToListAsync(ct);
                if (locked.Count == 0) return null;
                var run = await runs.GetByIdAsync(new RunId(scope.RunId), ct);
                if (run is null || run.Id.Value != scope.RunId || run.PlayerId != scope.OwnerId
                    || run.ExplorationMode != ExplorationMode.Spatial || run.Mode != RunMode.Normal
                    || !run.Rooms.Any(room => room.Id.Value == scope.RoomId && room.IsEntranceHall))
                    return null;
                var sourceIsCurrent = run.CurrentRoomId.Value == scope.RoomId;
                var revision = run.Revision;
                callbackStarted = true;
                var commit = await prepare(run, ct);

                if (commit.Result.Status != SpatialHallDepartureStatus.Applied)
                {
                    if (commit.Arrival is not null || db.ChangeTracker.HasChanges())
                        throw new InvalidOperationException("A read-only departure result staged writes.");
                    return commit.Result;
                }

                var confirmation = run.GetSpatialHallDepartureReceipt(new RoomId(scope.RoomId));
                if (!sourceIsCurrent || !run.CurrentRoom.IsPalier || run.CurrentRoomId.Value == scope.RoomId
                    || confirmation is null || confirmation.DestinationRoomId != run.CurrentRoomId
                    || confirmation.ExpectedRunRevision != revision || commit.Arrival is not { } arrival
                    || arrival.RoomInstanceId != run.CurrentRoomId.Value || arrival.OwnerId != scope.OwnerId
                    || arrival.LayoutKey != ISpatialRunPalierArrivalPreparation.LayoutKey
                    || confirmation.AppliedRunRevision != revision + 1
                    || commit.Result.View != new SpatialHallDepartureView(scope.RoomId, arrival.RoomInstanceId,
                        confirmation.DuelId.Value, confirmation.AppliedRunRevision))
                    throw new InvalidOperationException("The authorized Hall departure did not supply the canonical Palier arrival.");

                db.SpatialHallDepartureScope = new(scope, arrival.RoomInstanceId);
                await runs.UpdateAsync(run, ct);
                db.SpatialRunHallSessions.Add(new SpatialRunHallSessionEntity
                {
                    RunId = scope.RunId, RoomInstanceId = arrival.RoomInstanceId, StorageRevision = arrival.StorageRevision,
                    SnapshotJson = JsonSerializer.Serialize(arrival, SnapshotOptions),
                });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return commit.Result;
            }
            catch (Exception ex) when (IsWriteConflict(ex) && !callbackStarted && attempt < 3)
            {
                ct.ThrowIfCancellationRequested();
            }
            catch (Exception ex) when (IsWriteConflict(ex))
            {
                throw new ConflictException("La traversée du seuil a changé. Actualise avant de réessayer.");
            }
            finally
            {
                db.SpatialHallDepartureScope = null;
                db.ChangeTracker.Clear();
            }
        }
    }

    private static bool IsWriteConflict(Exception exception)
    {
        for (Exception? cause = exception; cause is not null; cause = cause.InnerException)
            if (cause is DbUpdateConcurrencyException
                || cause is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected })
                return true;
        return false;
    }
}
