using System.Data;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.GameEngine.Infrastructure.Persistence.Repositories;

public sealed class EfSpatialRunCombatTransaction(GameEngineDbContext db, IRunRepository runs)
    : ISpatialRunCombatTransaction, ISpatialRunPalaceTransaction
{
    private const int LockAttempts = 3;

    public Task<T?> ExecuteAsync<T>(SpatialRunScope scope,
        Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken) where T : class => ExecuteCoreAsync(scope, action, false, cancellationToken);

    Task<T?> ISpatialRunPalaceTransaction.ExecuteNarrativeAsync<T>(SpatialRunScope scope,
        Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action,
        CancellationToken cancellationToken) where T : class => ExecuteCoreAsync(scope, action, true, cancellationToken);

    private async Task<T?> ExecuteCoreAsync<T>(SpatialRunScope scope,
        Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action, bool narrative,
        CancellationToken cancellationToken) where T : class
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(action);
        if (scope.OwnerId == Guid.Empty || scope.RunId == Guid.Empty || scope.RoomId == Guid.Empty)
            return null;
        if (db.Database.CurrentTransaction is not null || db.SpatialCombatWriteScope is not null
            || db.SpatialNarrativeWriteScope is not null)
            throw new InvalidOperationException("The spatial mutation boundary owns its database transaction.");
        if (db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("The spatial mutation boundary cannot commit unrelated staged writes.");
        db.ChangeTracker.Clear();

        for (var attempt = 1; ; attempt++)
        {
            var callbackStarted = false;
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable, cancellationToken);
                var locked = await db.Database.SqlQuery<Guid>($"""
                    SELECT r.id AS "Value"
                    FROM runs AS r
                    JOIN run_rooms AS room ON room.run_id = r.id AND room.id = r.current_room_id
                    WHERE r.id = {scope.RunId} AND r.player_id = {scope.OwnerId}
                      AND r.current_room_id = {scope.RoomId}
                      AND r.exploration_mode = {(int)ExplorationMode.Spatial} AND r.mode = {nameof(RunMode.Normal)}
                      AND r.generator_version = {Room.InfiniteWayLayout}
                      AND (room.catalog_room_key = {Room.HallCatalogKey}
                        OR ({narrative || scope.OrdinaryBattle} AND room.catalog_room_key = {Room.PalierCatalogKey}))
                    FOR UPDATE OF r
                    """).ToListAsync(cancellationToken);
                if (locked.Count == 0) return null;

                var run = await runs.GetByIdAsync(new RunId(scope.RunId), cancellationToken);
                if (run is null || run.Id.Value != scope.RunId || run.PlayerId != scope.OwnerId
                    || run.ExplorationMode != ExplorationMode.Spatial || run.Mode != RunMode.Normal
                    || run.CurrentRoomId.Value != scope.RoomId || !(run.CurrentRoom.IsEntranceHall || ((narrative || scope.OrdinaryBattle) && run.CurrentRoom.IsPalier)))
                    return null;

                // This boundary also reads snapshots while combat is active or the run is terminal.
                // The normal movement store deliberately refuses those states.
                var row = await db.SpatialRunHallSessions.AsNoTracking().SingleOrDefaultAsync(
                    session => session.RunId == scope.RunId && session.RoomInstanceId == scope.RoomId, cancellationToken);
                var snapshot = EfSpatialRunHallStore.DecodeSnapshot(scope, row);

                if (narrative) db.SpatialNarrativeWriteScope = scope;
                else db.SpatialCombatWriteScope = scope;
                callbackStarted = true;
                var result = await action(run, snapshot, cancellationToken);
                if (snapshot?.Patrol is { Pending: true } patrol && scope.OrdinaryBattle &&
                    result is SpatialHallStartResult { Status: SpatialHallStartStatus.Started } && snapshot.Walk is { } walk)
                {
                    var settled = snapshot with { StableCell = walk.Path[^1], Walk = null,
                        StorageRevision = snapshot.StorageRevision + 1, Patrol = patrol.Consumed(scope.RoomId) };
                    var json = System.Text.Json.JsonSerializer.Serialize(settled, EfSpatialRunHallStore.SnapshotOptions);
                    var changed = await db.SpatialRunHallSessions.Where(s => s.RunId == scope.RunId &&
                        s.RoomInstanceId == scope.RoomId && s.StorageRevision == snapshot.StorageRevision)
                        .ExecuteUpdateAsync(set => set.SetProperty(s => s.StorageRevision, settled.StorageRevision)
                            .SetProperty(s => s.SnapshotJson, json), cancellationToken);
                    if (changed != 1) throw new InvalidOperationException("La marche a changé pendant la rencontre.");
                }
                if (db.ChangeTracker.HasChanges())
                    await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return result;
            }
            catch (Exception ex) when (IsWriteConflict(ex) && !callbackStarted && attempt < LockAttempts)
            {
                // A concurrent delete/reinsert can invalidate a Serializable lock snapshot. Retry
                // only before invoking the callback; a fresh snapshot sees the winner's revision.
                cancellationToken.ThrowIfCancellationRequested();
            }
            catch (Exception ex) when (IsWriteConflict(ex))
            {
                throw new ConflictException("La traversée ou le combat a changé entre-temps. Actualise avant de réessayer.");
            }
            finally
            {
                db.SpatialCombatWriteScope = null;
                db.SpatialNarrativeWriteScope = null;
                // The transaction has already disposed (rollback if needed) when this runs.
                // Detached in-memory graph/outbox entities must never be resaved after rollback.
                db.ChangeTracker.Clear();
            }
        }
    }

    private static bool IsWriteConflict(Exception exception)
    {
        for (Exception? err = exception; err is not null; err = err.InnerException)
        {
            if (err is DbUpdateConcurrencyException
                || err is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected })
                return true;
        }
        return false;
    }
}
