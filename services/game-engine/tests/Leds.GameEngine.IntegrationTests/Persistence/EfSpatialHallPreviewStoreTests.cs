using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialHallPreviewStoreTests(GameEnginePostgresFixture fixture)
{
    [Fact]
    public async Task MigrationPreservesACompleteSnapshotAndKeepsOwnersSeparate()
    {
        var (database, connectionString) = fixture.CreateContext();
        using var primaryContext = database;
        var store = new EfSpatialHallPreviewStore(primaryContext);
        var owner = Guid.NewGuid();
        var otherOwner = Guid.NewGuid();
        var initial = Session(owner);
        var other = Session(otherOwner);
        var changed = WithMovement(initial, new(3, 5));

        primaryContext.Database.HasPendingModelChanges().Should().BeFalse();
        (await store.ReadAsync(owner, CancellationToken.None)).Should().BeNull();
        (await store.TryCreateAsync(initial, CancellationToken.None)).Should().BeTrue();
        (await store.ReadAsync(otherOwner, CancellationToken.None)).Should().BeNull();
        (await store.TryCreateAsync(other, CancellationToken.None)).Should().BeTrue();
        (await store.TrySaveAsync(changed with { OwnerId = otherOwner }, 0, CancellationToken.None))
            .Should().BeFalse();

        (await store.TrySaveAsync(changed, 0, CancellationToken.None)).Should().BeTrue();
        using var reloaded = fixture.CreateContext(connectionString);
        var afterRestart = new EfSpatialHallPreviewStore(reloaded);
        (await afterRestart.ReadAsync(owner, CancellationToken.None)).Should().BeEquivalentTo(changed);
        (await afterRestart.ReadAsync(otherOwner, CancellationToken.None)).Should().BeEquivalentTo(other);
        (await reloaded.Runs.CountAsync()).Should().Be(0);
        (await reloaded.OutboxMessages.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ConcurrentCreationIsOnePerOwnerAndDoesNotReplaceTheWinningInstance()
    {
        var (database, connectionString) = fixture.CreateContext();
        using var lookup = database;
        using var leftContext = fixture.CreateContext(connectionString);
        using var rightContext = fixture.CreateContext(connectionString);
        var owner = Guid.NewGuid();
        var left = Session(owner);
        var right = Session(owner);

        var results = await Task.WhenAll(
            new EfSpatialHallPreviewStore(leftContext).TryCreateAsync(left, CancellationToken.None),
            new EfSpatialHallPreviewStore(rightContext).TryCreateAsync(right, CancellationToken.None));

        results.Should().ContainSingle(result => result);
        var winningSession = results[0] ? left : right;
        var store = new EfSpatialHallPreviewStore(lookup);
        (await store.ReadAsync(owner, CancellationToken.None)).Should().BeEquivalentTo(winningSession);
        (await store.TrySaveAsync(WithMovement(results[0] ? right : left, new(3, 5)), 0, CancellationToken.None))
            .Should().BeFalse("CAS must also match the room instance");
    }

    [Fact]
    public async Task ConcurrentOrdersCommitExactlyOneRevisionAndReceipt()
    {
        var (database, connectionString) = fixture.CreateContext();
        using var primaryContext = database;
        using var leftContext = fixture.CreateContext(connectionString);
        using var rightContext = fixture.CreateContext(connectionString);
        var store = new EfSpatialHallPreviewStore(primaryContext);
        var initial = Session(Guid.NewGuid());
        (await store.TryCreateAsync(initial, CancellationToken.None)).Should().BeTrue();

        var left = WithMovement(initial, new(3, 5));
        var right = WithMovement(initial, new(2, 6));
        var results = await Task.WhenAll(
            new EfSpatialHallPreviewStore(leftContext).TrySaveAsync(left, 0, CancellationToken.None),
            new EfSpatialHallPreviewStore(rightContext).TrySaveAsync(right, 0, CancellationToken.None));

        results.Should().ContainSingle(result => result);
        var winner = results[0] ? left : right;
        var loser = results[0] ? right : left;
        (await store.TrySaveAsync(loser, 0, CancellationToken.None)).Should().BeFalse();
        (await store.ReadAsync(initial.OwnerId, CancellationToken.None)).Should().BeEquivalentTo(winner);
    }

    [Fact]
    public async Task InvalidStorageRevisionAndIdentityAreRejectedBeforeMutation()
    {
        var (database, _) = fixture.CreateContext();
        using var context = database;
        var store = new EfSpatialHallPreviewStore(context);
        var initial = Session(Guid.NewGuid());
        var invalidNew = () => store.TryCreateAsync(initial with { StorageRevision = 1 }, CancellationToken.None);
        var missingOwner = () => store.ReadAsync(Guid.Empty, CancellationToken.None);
        var badGeometry = () => store.TryCreateAsync(initial with { GeometryRevision = 0 }, CancellationToken.None);
        var wrongUpdate = () => store.TrySaveAsync(initial with { StorageRevision = 3 }, 0, CancellationToken.None);

        await invalidNew.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await missingOwner.Should().ThrowAsync<ArgumentException>();
        await badGeometry.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await wrongUpdate.Should().ThrowAsync<ArgumentOutOfRangeException>();
        (await store.ReadAsync(initial.OwnerId, CancellationToken.None)).Should().BeNull();
    }

    private static SpatialPreviewSession Session(Guid owner) =>
        new(owner, Guid.NewGuid(), "hall.spatial.1", GeometryRevision: 1, StorageRevision: 0,
            MovementRevision: 0, StableCell: new(2, 5), Walk: null, Receipts: []);

    private static SpatialPreviewSession WithMovement(SpatialPreviewSession initial, SpatialCell destination)
    {
        var now = new DateTimeOffset(2026, 12, 19, 17, 0, 0, TimeSpan.Zero);
        var walk = new SpatialPreviewWalk(Guid.NewGuid(), now, [initial.StableCell, destination]);
        var order = new SpatialPreviewOrder(
            Guid.NewGuid(), initial.RoomInstanceId, 0, initial.GeometryRevision, destination, StopMovementId: null);
        var view = new SpatialPreviewView(
            initial.RoomInstanceId, initial.LayoutKey, initial.GeometryRevision, Revision: 1,
            initial.StableCell, initial.StableCell.Column, initial.StableCell.Row, HasArrived: false, now, walk);
        return initial with
        {
            StorageRevision = 1,
            MovementRevision = 1,
            Walk = walk,
            Receipts = [new(order, view)],
        };
    }
}
