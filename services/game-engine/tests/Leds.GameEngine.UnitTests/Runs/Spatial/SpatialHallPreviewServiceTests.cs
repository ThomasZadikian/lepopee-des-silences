using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialHallPreviewServiceTests
{
    private static readonly Guid Owner = new("11111111-1111-4111-8111-111111111111");
    private static readonly Guid Stranger = new("22222222-2222-4222-8222-222222222222");
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly ISpatialHallPreviewLayout Layout = new PreviewLayout(
        new("hall.spatial.1", 1, .25, new(0, 0), new SpatialNavigationGrid(6, 6, [new(4, 4)])));
    private readonly MemoryStore _store = new();
    private readonly Clock _time = new();

    private SpatialHallPreviewService Service() => new(_store, Layout, _time);

    [Fact]
    public async Task Reopening_reloads_the_owned_instance_and_projects_a_finished_walk_without_saving()
    {
        var opened = (await Service().OpenAsync(Owner, default)).View!;
        opened.Revision.Should().Be(0);
        var move = Move(opened, new(4, 0));
        (await Service().ExecuteAsync(Owner, move, default)).Status.Should().Be(SpatialPreviewStatus.Ok);

        _time.Now = Start.AddMilliseconds(135);
        var ongoing = (await Service().OpenAsync(Owner, default)).View!;
        ongoing.RoomInstanceId.Should().Be(opened.RoomInstanceId);
        ongoing.HasArrived.Should().BeFalse();
        ongoing.LastReachedCell.Should().Be(new SpatialCell(1, 0));

        _time.Now = Start.AddSeconds(1);
        var finished = (await Service().ReadAsync(Owner, opened.RoomInstanceId, default)).View!;
        finished.HasArrived.Should().BeTrue();
        finished.LastReachedCell.Should().Be(new SpatialCell(4, 0));
        finished.Revision.Should().Be(1);
        _store.Saves.Should().Be(1);
    }

    [Fact]
    public async Task Applies_a_stable_receipt_before_new_revision_checks_but_rejects_reuse_with_other_payload()
    {
        var opened = (await Service().OpenAsync(Owner, default)).View!;
        var order = Move(opened, new(3, 0));
        var accepted = (await Service().ExecuteAsync(Owner, order, default)).View!;
        _time.Now = Start.AddSeconds(1);
        var replay = (await Service().ExecuteAsync(Owner, order, default)).View!;
        replay.Should().BeEquivalentTo(accepted);
        _store.Saves.Should().Be(1);
        (await Service().ExecuteAsync(Owner, order with { Target = new(0, 5) }, default)).Status
            .Should().Be(SpatialPreviewStatus.DuplicatePayload);
        (await Service().ExecuteAsync(Owner, Move(opened, new(0, 4)), default)).Status
            .Should().Be(SpatialPreviewStatus.StaleRevision);
        (await Service().ExecuteAsync(Owner, Move(accepted, new(4, 4)), default)).Status
            .Should().Be(SpatialPreviewStatus.Unreachable);
        (await Service().ExecuteAsync(Owner, Move(accepted, new(0, 1)) with { ExpectedGeometryRevision = 2 }, default)).Status
            .Should().Be(SpatialPreviewStatus.StaleGeometry);
        _store.Saves.Should().Be(1);
    }

    [Fact]
    public async Task Ownership_is_independent_of_the_room_id_and_an_obsolete_stop_never_stops_the_new_walk()
    {
        var opened = (await Service().OpenAsync(Owner, default)).View!;
        var strangers = (await Service().OpenAsync(Stranger, default)).View!;
        strangers.RoomInstanceId.Should().NotBe(opened.RoomInstanceId);
        (await Service().ReadAsync(Stranger, opened.RoomInstanceId, default)).Status.Should().Be(SpatialPreviewStatus.NotFound);
        var first = Move(opened, new(5, 0));
        (await Service().ExecuteAsync(Stranger, first, default)).Status.Should().Be(SpatialPreviewStatus.NotFound);

        var moved = (await Service().ExecuteAsync(Owner, first, default)).View!;
        var next = Move(moved, new(0, 4));
        var retargeted = (await Service().ExecuteAsync(Owner, next, default)).View!;
        var lateStop = new SpatialPreviewOrder(Guid.NewGuid(), opened.RoomInstanceId, moved.Revision,
            opened.GeometryRevision, null, first.RequestId);
        (await Service().ExecuteAsync(Owner, lateStop, default)).View!.Walk!.MovementId.Should().Be(next.RequestId);
        _store.Saves.Should().Be(2);

        _time.Now = Start.AddMilliseconds(105);
        var stop = new SpatialPreviewOrder(Guid.NewGuid(), opened.RoomInstanceId, retargeted.Revision,
            opened.GeometryRevision, null, next.RequestId);
        var stopped = (await Service().ExecuteAsync(Owner, stop, default)).View!;
        stopped.HasArrived.Should().BeTrue();
        stopped.Walk.Should().BeNull();
        stopped.LastReachedCell.Should().Be(new SpatialCell(0, 1));
    }

    [Fact]
    public async Task Conflicting_store_write_reloads_the_winner_and_replays_its_receipt()
    {
        var opened = (await Service().OpenAsync(Owner, default)).View!;
        var move = Move(opened, new(4, 0));
        _store.SimulateCompetingCommit = true;
        var result = await Service().ExecuteAsync(Owner, move, default);
        result.View!.Walk!.MovementId.Should().Be(move.RequestId);
        result.View.Revision.Should().Be(1);
        _store.Saves.Should().Be(1);
    }

    private static SpatialPreviewOrder Move(SpatialPreviewView view, SpatialCell cell) =>
        new(Guid.NewGuid(), view.RoomInstanceId, view.Revision, view.GeometryRevision, cell, null);

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = Start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed record PreviewLayout(SpatialPreviewLayout Hall) : ISpatialHallPreviewLayout;

    private sealed class MemoryStore : ISpatialHallPreviewStore
    {
        private readonly Dictionary<Guid, SpatialPreviewSession> _sessions = new();
        public bool SimulateCompetingCommit { get; set; }
        public int Saves { get; private set; }

        public Task<SpatialPreviewSession?> ReadAsync(Guid ownerId, CancellationToken cancellationToken) =>
            Task.FromResult(_sessions.GetValueOrDefault(ownerId));

        public Task<bool> TryCreateAsync(SpatialPreviewSession session, CancellationToken cancellationToken) =>
            Task.FromResult(_sessions.TryAdd(session.OwnerId, session));

        public Task<bool> TrySaveAsync(SpatialPreviewSession session, long expectedStorageRevision,
            CancellationToken cancellationToken)
        {
            if (_sessions[session.OwnerId].StorageRevision != expectedStorageRevision)
                return Task.FromResult(false);
            _sessions[session.OwnerId] = session;
            Saves++;
            var competed = SimulateCompetingCommit;
            SimulateCompetingCommit = false;
            return Task.FromResult(!competed);
        }
    }
}
