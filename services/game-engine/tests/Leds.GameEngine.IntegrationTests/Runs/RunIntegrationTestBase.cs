using FluentAssertions;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

public abstract class RunIntegrationTestBase : IDisposable
{
    private readonly WebApplicationFactory<Program> _hall;
    protected readonly HttpClient Client;

    protected RunIntegrationTestBase(GameEngineApiFactory factory)
    {
        factory.ResetDatabase();
        _hall = SpatialRunHallNavigationEndpointTests.HallHost(factory);
        Client = _hall.CreateClient();
        Client.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        Client.DefaultRequestHeaders.Add("X-Test-Player-Id", GameEngineApiFactory.TestPlayerId.ToString());
    }

    protected async Task<StartRunResponse> StartRunAsync()
    {
        using var response = await Client.PostAsJsonAsync("/api/v2/runs", new { PlayerId = GameEngineApiFactory.TestPlayerId });
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: await response.Content.ReadAsStringAsync());
        var payload = (await response.Content.ReadFromJsonAsync<StartRunResponse>())!;
        payload.Run.ExplorationMode.Should().Be("spatial");
        payload.Run.CurrentRoom.Nodes.Should().BeEmpty();
        return payload;
    }

    public void Dispose()
    {
        Client.Dispose();
        _hall.Dispose();
        GC.SuppressFinalize(this);
    }
}
