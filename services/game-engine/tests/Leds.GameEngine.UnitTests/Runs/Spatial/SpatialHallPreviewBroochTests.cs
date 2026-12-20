using System.Text.Json;
using System.Text.Json.Nodes;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialHallPreviewBroochTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly SpatialCell Entry = new(0, 0);
    private static readonly SpatialCell ConsoleAnchor = new(8, 0);

    private readonly MemoryStore _store = new();
    private readonly Clock _time = new();

    [Fact]
    public async Task Arrival_does_not_trigger_a_choice_and_a_complete_round_trip_resolves_the_brooch_once()
    {
        var service = Service();
        var opened = (await service.OpenAsync(Owner, default)).View!;
        opened.BroochStage.Should().Be("unoffered");
        opened.InteractionRevision.Should().Be(0);
        var accepted = (await service.InteractAsync(Owner, Choice(opened, "accept"), default)).View!;
        accepted.BroochStage.Should().Be("looking");
        accepted.Revision.Should().Be(0);
        accepted.InteractionRevision.Should().Be(1);

        (await service.InteractAsync(Owner, Choice(accepted, "take"), default)).Status
            .Should().Be(SpatialPreviewStatus.OutOfRange);
        var walking = await MoveTo(service, accepted, ConsoleAnchor);
        walking.HasArrived.Should().BeFalse();
        (await service.InteractAsync(Owner, Choice(walking, "take"), default)).Status
            .Should().Be(SpatialPreviewStatus.NotArrived);
        _time.Advance();
        var arrived = (await service.ReadAsync(Owner, opened.RoomInstanceId, default)).View!;
        arrived.BroochStage.Should().Be("looking");
        arrived.InteractionRevision.Should().Be(1);

        var found = (await service.InteractAsync(Owner, Choice(arrived, "take"), default)).View!;
        found.BroochStage.Should().Be("found");
        found.Revision.Should().Be(walking.Revision);
        found.InteractionRevision.Should().Be(2);

        (await service.InteractAsync(Owner, Choice(found, "return"), default)).Status
            .Should().Be(SpatialPreviewStatus.OutOfRange);
        var returning = await MoveTo(service, found, Entry);
        _time.Advance();
        var returnOrder = Choice(returning, "return");
        var handedBack = (await service.InteractAsync(Owner, returnOrder, default)).View!;
        handedBack.BroochStage.Should().Be("returned");
        handedBack.InteractionRevision.Should().Be(3);
        (await Service().OpenAsync(Owner, default)).View!.BroochStage.Should().Be("returned");
        (await service.InteractAsync(Owner, Choice(handedBack, "return"), default)).Status
            .Should().Be(SpatialPreviewStatus.InvalidInteractionState);
        (await service.InteractAsync(Owner, returnOrder, default)).View.Should().BeEquivalentTo(handedBack);
        _store.Saves.Should().Be(5, "two movement orders and three business decisions are the only writes");
    }

    [Fact]
    public async Task An_obscured_servant_rejects_the_choice_even_when_within_range()
    {
        var service = Service(servant: new(2, 0), blocked: [new(1, 0)]);
        var opened = (await service.OpenAsync(Owner, default)).View!;
        (await service.InteractAsync(Owner, Choice(opened, "accept"), default)).Status
            .Should().Be(SpatialPreviewStatus.Obscured);
        _store.Saves.Should().Be(0);
    }

    [Fact]
    public async Task Declining_is_terminal_but_never_turns_approaching_the_console_into_a_blocker()
    {
        var service = Service();
        var opened = (await service.OpenAsync(Owner, default)).View!;
        var declined = (await service.InteractAsync(Owner, Choice(opened, "decline"), default)).View!;
        declined.BroochStage.Should().Be("declined");
        (await service.InteractAsync(Owner, Choice(declined, "accept"), default)).Status
            .Should().Be(SpatialPreviewStatus.InvalidInteractionState);
        var atConsole = await MoveTo(service, declined, ConsoleAnchor);
        _time.Advance();
        (await service.InteractAsync(Owner, Choice(atConsole, "take"), default)).Status
            .Should().Be(SpatialPreviewStatus.InvalidInteractionState);
        _store.Saves.Should().Be(2);
    }

    [Fact]
    public async Task Ownership_geometry_and_both_revisions_are_checked_before_a_write()
    {
        var service = Service();
        var opened = (await service.OpenAsync(Owner, default)).View!;
        _ = await service.OpenAsync(Stranger, default);
        var order = Choice(opened, "accept");
        (await service.InteractAsync(Stranger, order, default)).Status.Should().Be(SpatialPreviewStatus.NotFound);
        (await service.InteractAsync(Owner, order with { RoomInstanceId = Guid.NewGuid() }, default)).Status
            .Should().Be(SpatialPreviewStatus.NotFound);
        (await service.InteractAsync(Owner, order with { ExpectedGeometryRevision = 2 }, default)).Status
            .Should().Be(SpatialPreviewStatus.StaleGeometry);
        (await service.InteractAsync(Owner, order with { ExpectedRevision = 1 }, default)).Status
            .Should().Be(SpatialPreviewStatus.StaleRevision);
        (await service.InteractAsync(Owner, order with { ExpectedInteractionRevision = 1 }, default)).Status
            .Should().Be(SpatialPreviewStatus.StaleInteractionRevision);
        (await service.InteractAsync(Owner, order with { Action = "inspect" }, default)).Status
            .Should().Be(SpatialPreviewStatus.BadRequest);
        _store.Saves.Should().Be(0);
    }

    [Fact]
    public async Task A_competing_identical_choice_replays_exactly_and_request_ids_are_shared_between_command_kinds()
    {
        var service = Service();
        var opened = (await service.OpenAsync(Owner, default)).View!;
        var order = Choice(opened, "accept");
        _store.SimulateCompetingCommit = true;
        var accepted = (await service.InteractAsync(Owner, order, default)).View!;
        _time.Advance();
        (await service.InteractAsync(Owner, order, default)).View.Should().BeEquivalentTo(accepted);
        (await service.InteractAsync(Owner, order with { Action = "decline" }, default)).Status
            .Should().Be(SpatialPreviewStatus.DuplicatePayload);
        (await service.ExecuteAsync(Owner, new SpatialPreviewOrder(order.RequestId,
            opened.RoomInstanceId, 0, opened.GeometryRevision, ConsoleAnchor, null), default)).Status
            .Should().Be(SpatialPreviewStatus.DuplicatePayload);
        _store.Saves.Should().Be(1);

        var movement = new SpatialPreviewOrder(Guid.NewGuid(), opened.RoomInstanceId, 0,
            opened.GeometryRevision, Entry, null);
        (await service.ExecuteAsync(Owner, movement, default)).Status.Should().Be(SpatialPreviewStatus.Ok);
        (await service.InteractAsync(Owner, Choice(accepted, "decline") with { RequestId = movement.RequestId },
            default)).Status.Should().Be(SpatialPreviewStatus.DuplicatePayload);
    }

    [Fact]
    public async Task Existing_movement_only_snapshots_default_to_the_unoffered_stage()
    {
        var service = Service();
        var opened = (await service.OpenAsync(Owner, default)).View!;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var legacy = JsonSerializer.SerializeToNode(
            await _store.ReadAsync(Owner, default), options)!.AsObject();
        legacy.Remove("broochStage").Should().BeTrue();
        legacy.Remove("interactionRevision").Should().BeTrue();
        legacy.Remove("interactionReceipts").Should().BeTrue();
        _store.Overwrite(legacy.Deserialize<SpatialPreviewSession>(options)!);

        var restored = (await service.ReadAsync(Owner, opened.RoomInstanceId, default)).View!;
        restored.BroochStage.Should().Be("unoffered");
        restored.InteractionRevision.Should().Be(0);
        var result = await service.InteractAsync(Owner, Choice(restored, "accept"), default);
        result.View!.BroochStage.Should().Be("looking");
    }

    private SpatialHallPreviewService Service(
        SpatialCell? servant = null, IEnumerable<SpatialCell>? blocked = null) =>
        new(_store, new PreviewLayout(new("hall.spatial.1", 1, .25, Entry,
            new SpatialNavigationGrid(12, 4, blocked ?? []),
            new(servant ?? Entry, 1.25), new(ConsoleAnchor, .75))), _time);

    private static async Task<SpatialPreviewView> MoveTo(
        SpatialHallPreviewService service, SpatialPreviewView view, SpatialCell destination)
    {
        var move = new SpatialPreviewOrder(Guid.NewGuid(), view.RoomInstanceId, view.Revision,
            view.GeometryRevision, destination, null);
        var result = await service.ExecuteAsync(Owner, move, default);
        result.Status.Should().Be(SpatialPreviewStatus.Ok);
        return result.View!;
    }

    private static SpatialPreviewInteractionOrder Choice(SpatialPreviewView view, string action) =>
        new(Guid.NewGuid(), view.RoomInstanceId, view.Revision, view.GeometryRevision, view.InteractionRevision, action);

    private sealed record PreviewLayout(SpatialPreviewLayout Hall) : ISpatialHallPreviewLayout;

    private sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance() => _now = _now.AddSeconds(2);
    }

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

            Overwrite(session);
            Saves++;
            var competed = SimulateCompetingCommit;
            SimulateCompetingCommit = false;
            return Task.FromResult(!competed);
        }

        public void Overwrite(SpatialPreviewSession session) => _sessions[session.OwnerId] = session;
    }
}
