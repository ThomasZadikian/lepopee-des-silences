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
        : base(factory.CreateClient())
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
        var allNodes = payload!.Run.CurrentRoom.Nodes.ToArray();

        payload.Run.CurrentRoom.TotalNodeCount.Should().BeGreaterThan(0,
            because: "authored rooms may legitimately contain more nodes than procedural rooms");
        allNodes.Should().NotBeEmpty();
        allNodes.Should().HaveCount(payload.Run.CurrentRoom.TotalNodeCount,
            because: "hover previews use the complete room graph");
        allNodes.Should().OnlyContain(node => node.State == "Available");
        payload.Run.CurrentRoom.BossPreview.Should().BeNull();
        payload.Run.CurrentRoom.AvailableNodes.Should().OnlyContain(node => node.Row == 0);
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
        member.Skills.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GetRunById_ShouldReturnPartySnapshot_AfterNodeSelection()
    {
        var (run, combatNode) = await StartRunWithCombatNodeAsync();
        var runId = run.Id;
        await EnterNodeAsync(runId, combatNode);

        var response = await _client.GetAsync($"/api/v2/runs/{runId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<GetRunByIdResponse>();

        payload.Should().NotBeNull();
        payload!.Run.Party.Should().NotBeNull(
            "party snapshot must remain available after node choice, independent of combat state");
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
