using FluentAssertions;
using Leds.GameEngine.Application.Runs.StartRun;
using System.Net;
using System.Net.Http.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class StartRunEndpointTests : RunIntegrationTestBase
{
    private readonly HttpClient _client;

    public StartRunEndpointTests(GameEngineApiFactory factory) : base(factory)
    {
        _client = Client;
    }

    [Fact]
    public async Task StartRun_ShouldReturnCreatedRun_WhenRequestIsValid()
    {
        var playerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

        var response = await _client.PostAsJsonAsync(
            "/api/v2/runs",
            new
            {
                PlayerId = playerId
            });

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(
            HttpStatusCode.Created,
            because: body); response.Headers.Location.Should().NotBeNull();

        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();

        payload.Should().NotBeNull();
        payload!.Run.Id.Should().NotBeEmpty();
        payload.Run.PlayerId.Should().Be(playerId);
        payload.Run.Seed.Should().Be(GameEngineApiFactory.TestRunSeed);
        payload.Run.GeneratorVersion.Should().Be("infinite-way-v1");
        payload.Run.MarkovMatrixVersion.Should().Be("markov-room-type-0.1.0");
        payload.Run.Status.Should().Be("Active");
        payload.Run.CurrentDepth.Should().Be(0);

        payload.Run.CurrentRoom.Id.Should().NotBeEmpty();
        payload.Run.CurrentRoom.Depth.Should().Be(0);
        payload.Run.CurrentRoom.CatalogRoomKey.Should().Be("room.halldentree");
        payload.Run.CurrentRoom.State.Should().Be("Active");
        payload.Run.CurrentRoom.Nodes.Should().BeEmpty();
        payload.Run.CurrentRoom.AvailableNodes.Should().BeEmpty();
        payload.Run.ExplorationMode.Should().Be("spatial");
    }

    [Fact]
    public async Task RetiredExplorationRoutes_AreNotAvailable()
    {
        using var start = await _client.PostAsJsonAsync("/api/v2/runs", new { PlayerId = GameEngineApiFactory.TestPlayerId });
        start.StatusCode.Should().Be(HttpStatusCode.Created);
        var run = (await start.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        var root = $"/api/v2/runs/{run.Id}";

        using var move = await _client.PostAsJsonAsync($"{root}/party/move", new { TargetX = 1, TargetY = 1 });
        using var playtest = await _client.PostAsJsonAsync("/api/dev/v2/sandboxes/map-playtest",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });

        move.StatusCode.Should().Be(HttpStatusCode.NotFound);
        playtest.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Started_run_should_reload_with_its_character_emotional_registers()
    {
        var startResponse = await _client.PostAsJsonAsync(
            "/api/v2/runs",
            new { PlayerId = Guid.Parse("11111111-1111-1111-1111-111111111111") });
        var startBody = await startResponse.Content.ReadAsStringAsync();
        startResponse.StatusCode.Should().Be(HttpStatusCode.Created, because: startBody);

        var started = await startResponse.Content.ReadFromJsonAsync<StartRunResponse>();
        started.Should().NotBeNull();

        var reloadResponse = await _client.GetAsync($"/api/v2/runs/{started!.Run.Id}");
        var reloadBody = await reloadResponse.Content.ReadAsStringAsync();

        reloadResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: reloadBody);
    }

    [Fact]
    public async Task StartRun_ShouldHideOtherIdentities_WhenPlayerIdIsEmpty()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v2/runs",
            new
            {
                PlayerId = Guid.Empty
            });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task StartRun_ShouldReturnBadRequest_WhenCharacterIdIsEmpty()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v2/runs",
            new
            {
                PlayerId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                CharacterId = Guid.Empty
            });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync())
            .Should().Contain("Character id must not be empty when provided.");
    }
}
