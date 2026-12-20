using FluentAssertions;
using Leds.GameEngine.Application.Runs.GetRunById;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class GetRunByIdEndpointTests : RunIntegrationTestBase
{
    private readonly HttpClient _client;

    public GetRunByIdEndpointTests(GameEngineApiFactory factory)
        : base(factory)
    {
        _client = Client;
    }

    [Fact]
    public async Task GetRunById_ShouldReturnRun_WhenRunExists()
    {
        var startRunResponse = await StartRunAsync();

        var response = await _client.GetAsync($"/api/v2/runs/{startRunResponse.Run.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<GetRunByIdResponse>();

        payload.Should().NotBeNull();
        payload!.Run.Id.Should().Be(startRunResponse.Run.Id);
        payload.Run.PlayerId.Should().Be(startRunResponse.Run.PlayerId);
        payload.Run.Status.Should().Be("Active");
        payload.Run.ExplorationMode.Should().Be("spatial");
        payload.Run.CurrentRoom.Nodes.Should().BeEmpty();
        payload.Run.CurrentRoom.AvailableNodes.Should().BeEmpty();
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        document.RootElement.GetProperty("run").TryGetProperty("palaceIndicators", out _)
            .Should().BeFalse("the orphan indicator projection is no longer part of the run API");
    }

    [Fact]
    public async Task GetOpenRunForPlayer_ShouldRecoverAnActiveRunWithoutItsId()
    {
        var startRunResponse = await StartRunAsync();

        var response = await _client.GetAsync(
            $"/api/v2/runs/open?playerId={startRunResponse.Run.PlayerId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content
            .ReadFromJsonAsync<Leds.GameEngine.Application.Runs.GetOpenRunForPlayer.GetOpenRunForPlayerResponse>();
        payload.Should().NotBeNull();
        payload!.Run.Should().NotBeNull();
        payload.Run!.Id.Should().Be(startRunResponse.Run.Id);
    }

    [Fact]
    public async Task GetRunById_ShouldReturnNotFound_WhenRunDoesNotExist()
    {
        var unknownRunId = Guid.NewGuid();

        var response = await _client.GetAsync($"/api/v2/runs/{unknownRunId}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var body = await response.Content.ReadAsStringAsync();

        body.Should().Contain("Resource not found.");
        body.Should().Contain($"Run with id '{unknownRunId}' was not found.");
    }

    [Fact]
    public async Task GetRunById_ShouldReturnPartySnapshot_AfterRunStart()
    {
        var startRunResponse = await StartRunAsync();

        var response = await _client.GetAsync($"/api/v2/runs/{startRunResponse.Run.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<GetRunByIdResponse>();

        payload.Should().NotBeNull();
        payload!.Run.Party.Should().NotBeNull("party snapshot must be present after run creation");
        payload.Run.Party!.Members.Should().NotBeEmpty();

        var member = payload.Run.Party.Members.First();
        member.DisplayName.Should().NotBeNullOrWhiteSpace();
        member.MaxVitality.Should().BeGreaterThan(0);
        member.CurrentVitality.Should().BeGreaterThan(0);
        member.CurrentVitality.Should().BeLessThanOrEqualTo(member.MaxVitality);
        member.IsActive.Should().BeTrue();
        member.Skills.Should().BeEquivalentTo(startRunResponse.Run.Party!.Members.First().Skills);
    }

    [Fact]
    public async Task GetRunById_ShouldReturnPartySnapshot_AfterOpeningTheWalk()
    {
        var run = (await StartRunAsync()).Run;
        var runId = run.Id;
        using var walk = await Client.PostAsync($"/api/v2/runs/{runId}/rooms/{run.CurrentRoom.Id}/spatial/session", null);
        walk.StatusCode.Should().Be(HttpStatusCode.OK);

        var response = await _client.GetAsync($"/api/v2/runs/{runId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<GetRunByIdResponse>();

        payload.Should().NotBeNull();
        payload!.Run.Party.Should().NotBeNull(
            "party snapshot must remain available after opening the walk, independent of combat state");
    }

    [Fact]
    public async Task StartRun_ShouldReturnPartySnapshotInInitialResponse()
    {
        var startRunResponse = await StartRunAsync();

        startRunResponse.Run.Party.Should().NotBeNull(
            "party snapshot must be available immediately after POST /api/v2/runs");
        startRunResponse.Run.Party!.Members.Should().NotBeEmpty();
    }

}
