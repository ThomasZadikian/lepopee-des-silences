using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.Infrastructure.Persistence;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallNavigationEndpointTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Palier_session_uses_its_own_geometry_and_resumes_without_activating_Hall_or_legacy_actions()
    {
        factory.ResetDatabase();
        var clock = new NavigationTestClock();
        using var hall = HallHost(factory, publishWatcher: true, navigationClock: clock);
        using var client = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        using var foreign = AsPlayer(hall, Guid.NewGuid());
        var room = Room.Create(0, RoomType.Memory, "palier-spatial-test", null,
            [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
        room.AttachCatalogBinding(new(Room.PalierCatalogKey, "Palier", null, null, null, null, null, true));
        var run = Run.StartNew(GameEngineApiFactory.TestPlayerId, "palier-spatial-test",
            Room.InfiniteWayLayout, "v1", room, DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(), explorationMode: ExplorationMode.Spatial);
        using (var scope = hall.Services.CreateScope())
            await new EfRunRepository(scope.ServiceProvider.GetRequiredService<GameEngineDbContext>()).AddAsync(run, default);

        var path = $"/api/v2/runs/{run.Id.Value}/rooms/{room.Id.Value}/spatial";
        using var stolen = await foreign.PostAsync($"{path}/session", content: null);
        stolen.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var session = await client.PostAsync($"{path}/session", content: null);
        var opened = await View(session);
        opened.LayoutKey.Should().Be("palier.spatial.1");
        opened.LastReachedCell.Should().Be(new SpatialCell(48, 72));

        var order = Move(opened) with { Target = new(48, 16) };
        using var intoTome = await client.PostAsJsonAsync($"{path}/commands", order with { Target = new(48, 9) });
        intoTome.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var movement = await client.PostAsJsonAsync($"{path}/commands", order);
        var walking = await View(movement);
        walking.Revision.Should().Be(1);
        walking.Walk!.Path[^1].Should().Be(order.Target!.Value);
        clock.Now += TimeSpan.FromMinutes(1);
        using var resumedHost = HallHost(factory, navigationClock: clock);
        using var resumed = AsPlayer(resumedHost, run.PlayerId);
        using var resume = await resumed.PostAsync($"{path}/session", content: null);
        var state = await View(resume);
        state.HasArrived.Should().BeTrue();
        state.LastReachedCell.Should().Be(order.Target!.Value);
        state.RoomInstanceId.Should().Be(room.Id.Value);
        state.LayoutKey.Should().Be(opened.LayoutKey);
        state.Revision.Should().Be(walking.Revision);
        using var watcher = await client.GetAsync($"{path}/encounters");
        watcher.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var rest = await client.GetAsync($"{path}/rest");
        rest.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var current = await client.GetAsync($"/api/v2/runs/{run.Id.Value}");
        var stored = (await current.Content.ReadFromJsonAsync<GetRunByIdResponse>())!.Run;
        stored.CurrentRoom.Id.Should().Be(room.Id.Value);
        stored.CurrentRoom.CatalogRoomKey.Should().Be(Room.PalierCatalogKey);
        stored.Revision.Should().Be(run.Revision);
    }

    [Fact]
    public async Task Resumes_the_real_rooms_walk_without_selecting_a_node_or_touching_party_or_run_revision()
    {
        factory.ResetDatabase();
        using var hall = HallHost(factory);
        using var client = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        var run = await Start(hall, GameEngineApiFactory.TestPlayerId);
        var path = PathFor(run);
        using var session = await client.PostAsync($"{path}/session", content: null);
        var opened = await View(session);
        opened.RoomInstanceId.Should().Be(run.CurrentRoom.Id);
        opened.LastReachedCell.Should().Be(new SpatialCell(48, 75));

        var order = Move(opened);
        var responses = await Task.WhenAll(client.PostAsJsonAsync($"{path}/commands", order),
            client.PostAsJsonAsync($"{path}/commands", order));
        using var one = responses[0];
        using var two = responses[1];
        var first = await View(one);
        (await two.Content.ReadAsStringAsync()).Should().Be(await one.Content.ReadAsStringAsync());
        first.Revision.Should().Be(1);

        using var resumedHost = HallHost(factory);
        using var resumed = AsPlayer(resumedHost, run.PlayerId);
        using var resume = await resumed.PostAsync($"{path}/session", content: null);
        var state = await View(resume);
        state.RoomInstanceId.Should().Be(run.CurrentRoom.Id);
        state.Revision.Should().Be(1);
        state.Walk!.Path.Should().Equal(first.Walk!.Path);
        using var read = await resumed.GetAsync($"/api/v2/runs/{run.Id}");
        var unchanged = (await read.Content.ReadFromJsonAsync<GetRunByIdResponse>())!.Run;
        unchanged.Revision.Should().Be(run.Revision);
        unchanged.CurrentRoom.Should().BeEquivalentTo(run.CurrentRoom);
        unchanged.Party!.Members.Should().HaveCount(3);
        unchanged.Party.Members.Should().BeEquivalentTo(run.Party!.Members);
    }

    [Fact]
    public async Task Rejects_foreign_or_closed_rooms_and_does_not_consume_the_test_pilots_session()
    {
        factory.ResetDatabase();
        using var hall = HallHost(factory);
        using var owner = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        var run = await Start(hall, GameEngineApiFactory.TestPlayerId);
        var path = PathFor(run);
        using var foreign = AsPlayer(hall, Guid.NewGuid());
        using var stolen = await foreign.PostAsync($"{path}/session", null);
        stolen.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var wrong = await owner.PostAsync($"/api/v2/runs/{run.Id}/rooms/{Guid.NewGuid()}/spatial/session", null);
        wrong.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var opened = await owner.PostAsync($"{path}/session", null);
        var state = await View(opened);
        using var pilot = await owner.PostAsync("/api/v2/hall-spatial-preview/session", null);
        (await View(pilot)).RoomInstanceId.Should().NotBe(state.RoomInstanceId);
        using var wrongBody = await owner.PostAsJsonAsync($"{path}/commands", Move(state) with { RoomInstanceId = Guid.NewGuid() });
        wrongBody.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var abandoned = await owner.PostAsync($"/api/v2/runs/{run.Id}/abandon", null);
        abandoned.StatusCode.Should().Be(HttpStatusCode.OK, because: await abandoned.Content.ReadAsStringAsync());
        using var closed = await owner.PostAsJsonAsync($"{path}/commands", Move(state));
        closed.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Watcher_preview_depends_on_publication_and_does_not_open_a_combat(bool published)
    {
        factory.ResetDatabase();
        using var hall = HallHost(factory, published);
        using var client = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        using var stranger = AsPlayer(hall, Guid.NewGuid());
        var run = await Start(hall, GameEngineApiFactory.TestPlayerId);
        var path = PathFor(run);
        using var foreign = await stranger.GetAsync($"{path}/encounters");
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var visible = await client.GetAsync($"{path}/encounters");
        visible.StatusCode.Should().Be(HttpStatusCode.OK, because: await visible.Content.ReadAsStringAsync());
        var preview = (await visible.Content.ReadFromJsonAsync<SpatialRunHallEncounters>())!;
        if (published)
        {
            var resident = preview.Encounters.Should().ContainSingle().Which;
            resident.Id.Should().Be("veilleur-tapis");
            resident.EnemyKey.Should().Be("canon.enemy.veilleur-tapis");
            resident.DisplayName.Should().Be("Le Veilleur");
            resident.ApproachCell.Should().Be(new SpatialCell(60, 38));
            resident.Range.Should().Be(1.25);
            resident.Enabled.Should().BeTrue();
        }
        else
            preview.Encounters.Should().BeEmpty();

        using var noSession = await client.GetAsync($"{path}/session");
        noSession.StatusCode.Should().Be(HttpStatusCode.NotFound, "reading the index must not initialize a walk");
        using var reloaded = await client.GetAsync($"/api/v2/runs/{run.Id}");
        var unchanged = (await reloaded.Content.ReadFromJsonAsync<GetRunByIdResponse>())!.Run;
        unchanged.Revision.Should().Be(run.Revision);
        unchanged.ActiveCombatId.Should().BeNull();
        unchanged.CurrentRoom.Should().BeEquivalentTo(run.CurrentRoom);
    }

    [Theory]
    [InlineData(true, "spatial")]
    [InlineData(false, "spatial")]
    public async Task Menu_start_ignores_obsolete_configuration_and_client_override(bool defaultToSpatial, string expectedMode)
    {
        factory.ResetDatabase();
        using var hall = HallHost(factory, defaultToSpatial: defaultToSpatial);
        using var owner = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        using var stranger = AsPlayer(hall, Guid.NewGuid());
        var body = new { PlayerId = GameEngineApiFactory.TestPlayerId, ExplorationMode = defaultToSpatial ? "legacyNode" : "spatial" };

        if (defaultToSpatial)
        {
            using var refused = await stranger.PostAsJsonAsync("/api/v2/runs", body);
            refused.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        using var started = await owner.PostAsJsonAsync("/api/v2/runs", body);
        started.StatusCode.Should().Be(HttpStatusCode.Created, because: await started.Content.ReadAsStringAsync());
        var run = (await started.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        run.ExplorationMode.Should().Be(expectedMode);
        run.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);

        using var resume = await owner.GetAsync($"/api/v2/runs/{run.Id}");
        var saved = (await resume.Content.ReadFromJsonAsync<GetRunByIdResponse>())!.Run;
        saved.Id.Should().Be(run.Id);
        saved.ExplorationMode.Should().Be(expectedMode);
        saved.CurrentRoom.Nodes.Should().BeEmpty();
        using var exposed = await stranger.GetAsync($"/api/v2/runs/{run.Id}");
        exposed.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var session = await owner.PostAsync($"{PathFor(run)}/session", content: null);
        session.StatusCode.Should().Be(HttpStatusCode.OK, because: await session.Content.ReadAsStringAsync());
        var foyer = (await session.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        foyer.LastReachedCell.Should().Be(new SpatialCell(48, 75));
    }

    internal static WebApplicationFactory<Program> HallHost(GameEngineApiFactory factory, bool publishWatcher = false, bool defaultToSpatial = false,
        bool fourParty = false, TimeProvider? navigationClock = null, int patrolLimit = 0) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HallSpatialRun:Enabled"] = "true",
                ["HallSpatialRun:DefaultForNewRuns"] = defaultToSpatial.ToString(),
                ["HallSpatialPreview:Enabled"] = "true",
            }));
            builder.ConfigureTestServices(services =>
            {
                // These scenarios script exact routes to authored sites. Test interruptions independently.
                services.AddSingleton<SpatialPatrolFactory>((_, _, _) => new SpatialPatrol("ordinaire", patrolLimit, 0, 0, 4));
                services.RemoveAll<ICatalogContentGateway>();
                if (navigationClock is not null)
                {
                    services.RemoveAll<TimeProvider>();
                    services.AddSingleton(navigationClock);
                }
                services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
                {
                    RoomDefinitions = [new CatalogRoomDefinition(Room.HallCatalogKey, "Hall", "", null,
                        "Palais intérieur", "Common", "Welcome", 0, int.MaxValue, 1, null, null, null,
                        null, null, false, "palais", true, false, [])],
                    WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", Room.HallCatalogKey)],
                ActiveEnemyDefinitions = publishWatcher ? [
                    new CatalogEnemyDefinition("canon.enemy.veilleur-tapis", "Le Veilleur", "Gardien du Hall", "Guard",
                        ["Threshold"], 2, 1, 5, ["hall", "unique-escort"], ["skill.hall.watcher.attack"], 2,
                        BoundRoomKeys: [Room.HallCatalogKey])
                ] : [],
                CharacterCombatDefinitions =
                [
                    new("character.player.self", "Protagonist", "adaptive", "memoire"),
                    new("character.mina", "Companion", "support", "folie"),
                    new("character.thomas", "Companion", "tank", "silence"),
                    new("character.mane", "Companion", "glass-cannon", "rupture")
                ]
                });
                services.RemoveAll<IPlayerRunSnapshotGateway>();
                services.AddSingleton<IPlayerRunSnapshotGateway>(new HallSpatialTestParty(fourParty));
            });
        });

    internal static async Task<RunDto> Start(WebApplicationFactory<Program> hall, Guid playerId)
    {
        using var scope = hall.Services.CreateScope();
        var result = await scope.ServiceProvider.GetRequiredService<ISender>().Send(
            new StartRunCommand(playerId, ExplorationMode: ExplorationMode.Spatial));
        return result.Run;
    }

    private static HttpClient AsPlayer(WebApplicationFactory<Program> hall, Guid owner)
    {
        var client = hall.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        client.DefaultRequestHeaders.Add("X-Test-Player-Id", owner.ToString());
        return client;
    }

    [Fact]
    public async Task Sprint_stops_at_persisted_patrol_and_reloading_does_not_skip_it()
    {
        factory.ResetDatabase();
        var clock = new NavigationTestClock();
        using var hall = HallHost(factory, navigationClock: clock, patrolLimit: 2);
        using var client = AsPlayer(hall, GameEngineApiFactory.TestPlayerId);
        var run = await Start(hall, GameEngineApiFactory.TestPlayerId);
        var path = PathFor(run);
        using var session = await client.PostAsync($"{path}/session", content: null);
        var order = Move(await View(session)) with { Sprint = true, Target = new(45,15) };
        using var movement = await client.PostAsJsonAsync($"{path}/commands", order);
        var walking = await View(movement);
        walking.Walk!.Speed.Should().BeApproximately(4.95, .001);
        walking.Walk.Path[^1].Should().NotBe(order.Target!.Value);
        walking.Ambush.Should().BeFalse();
        clock.Now += TimeSpan.FromMinutes(1);
        using var resumedHost = HallHost(factory, navigationClock: clock);
        using var resumed = AsPlayer(resumedHost, GameEngineApiFactory.TestPlayerId);
        using var resume = await resumed.PostAsync($"{path}/session", content: null);
        var state = await View(resume);
        state.Ambush.Should().BeTrue();
        state.PatrolsRemaining.Should().Be(2);
        using var bypass = await resumed.PostAsJsonAsync($"{path}/commands", Move(state));
        (await View(bypass)).LastReachedCell.Should().Be(walking.Walk.Path[^1]);
    }

    private static string PathFor(RunDto run) => $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";

    private static SpatialPreviewOrder Move(SpatialPreviewView opened) =>
        new(Guid.NewGuid(), opened.RoomInstanceId, opened.Revision, opened.GeometryRevision, new(27, 2), null);

    private static async Task<SpatialPreviewView> View(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
    }

    private sealed class NavigationTestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.Parse("2026-12-19T19:00:00Z");
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class HallSpatialTestParty(bool fourParty) : IPlayerRunSnapshotGateway
    {
        public Task<PlayerRunSnapshot> GetRunSnapshotAsync(Guid playerId, CancellationToken cancellationToken) =>
            Task.FromResult(new PlayerRunSnapshot(playerId, "Équipe d’intégration", [
                Member(playerId, "character.player.self", "Le Porteur", 112),
                .. (fourParty ? new[] { Member(Guid.NewGuid(), "character.mane", "Mané", 95) } : []),
                Member(Guid.NewGuid(), "character.mina", "Mina", 78),
                Member(Guid.NewGuid(), "character.thomas", "Thomas", 93),
            ]));

        private static PlayerRunSnapshotCharacter Member(Guid id, string key, string name, int health) =>
            new(id, key, name, new(health, 12, 8, 0, 20, 20, 10, 12, 0), []);
    }
}
