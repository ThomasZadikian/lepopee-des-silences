using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialHallPreviewEndpointTests(GameEngineApiFactory factory)
{
    private const string Base = "/api/v2/hall-spatial-preview";

    [Fact]
    public async Task Is_hidden_when_not_opted_in_and_cannot_be_enabled_in_production()
    {
        factory.ResetDatabase();
        using var development = Configure("Development", false);
        using var production = Configure("Production", true);
        using var a = Client(development);
        using var b = Client(production);
        (await a.PostAsync($"{Base}/session", content: null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await b.PostAsync($"{Base}/session", content: null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Requires_authentication_and_resumes_its_own_walk_across_new_server_hosts()
    {
        factory.ResetDatabase();
        var owner = Guid.NewGuid();
        var opened = default(SpatialPreviewView);
        var order = default(SpatialPreviewOrder);

        using (var enabled = Configure("Development", true))
        {
            using var anonymous = enabled.CreateClient();
            (await anonymous.PostAsync($"{Base}/session", content: null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            using var ownerClient = Client(enabled, owner);
            using var open = await ownerClient.PostAsync($"{Base}/session", content: null);
            open.StatusCode.Should().Be(HttpStatusCode.OK, because: await open.Content.ReadAsStringAsync());
            open.Headers.CacheControl!.NoStore.Should().BeTrue();
            opened = await open.Content.ReadFromJsonAsync<SpatialPreviewView>();
            opened!.HasArrived.Should().BeTrue();
            order = new SpatialPreviewOrder(Guid.NewGuid(), opened.RoomInstanceId, opened.Revision,
                opened.GeometryRevision, new SpatialCell(46, 70), null);
            using var moved = await ownerClient.PostAsJsonAsync($"{Base}/commands", order);
            moved.StatusCode.Should().Be(HttpStatusCode.OK, because: await moved.Content.ReadAsStringAsync());
            (await moved.Content.ReadFromJsonAsync<SpatialPreviewView>())!.Walk!.MovementId.Should().Be(order.RequestId);
        }

        // New host and scoped repository: neither the server instance nor the HTTP client
        // can hold the preview position in memory across this boundary.
        using var resumedHost = Configure("Development", true);
        using var resumed = Client(resumedHost, owner);
        using var read = await resumed.GetAsync($"{Base}/session/{opened!.RoomInstanceId}");
        read.StatusCode.Should().Be(HttpStatusCode.OK, because: await read.Content.ReadAsStringAsync());
        var found = (await read.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        found.RoomInstanceId.Should().Be(opened.RoomInstanceId);
        found.Revision.Should().Be(1);
        found.Walk!.MovementId.Should().Be(order!.RequestId);
        using var replay = await resumed.PostAsJsonAsync($"{Base}/commands", order);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);

        using var stranger = Client(resumedHost, Guid.NewGuid());
        (await stranger.GetAsync($"{Base}/session/{opened.RoomInstanceId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await stranger.PostAsJsonAsync($"{Base}/commands", order)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Parallel_requests_with_the_same_id_return_the_same_accepted_movement()
    {
        factory.ResetDatabase();
        using var enabled = Configure("Development", true);
        var owner = Guid.NewGuid();
        using var left = Client(enabled, owner);
        using var right = Client(enabled, owner);
        using var opened = await left.PostAsync($"{Base}/session", content: null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK, because: await opened.Content.ReadAsStringAsync());
        var state = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var order = new SpatialPreviewOrder(Guid.NewGuid(), state.RoomInstanceId, state.Revision,
            state.GeometryRevision, new SpatialCell(46, 70), null);

        var both = await Task.WhenAll(left.PostAsJsonAsync($"{Base}/commands", order),
            right.PostAsJsonAsync($"{Base}/commands", order));
        using var a = both[0];
        using var b = both[1];
        a.StatusCode.Should().Be(HttpStatusCode.OK, because: await a.Content.ReadAsStringAsync());
        b.StatusCode.Should().Be(HttpStatusCode.OK, because: await b.Content.ReadAsStringAsync());
        var first = (await a.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var second = (await b.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        second.Should().BeEquivalentTo(first);
        first.Revision.Should().Be(1);

        using var changed = await right.PostAsJsonAsync($"{Base}/commands", order with { Target = new(45, 70) });
        changed.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await changed.Content.ReadAsStringAsync()).Should().Contain("duplicate_payload");
    }

    private WebApplicationFactory<Program> Configure(string environment, bool enabled) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["HallSpatialPreview:Enabled"] = enabled.ToString() }));
        });

    private static HttpClient Client(WebApplicationFactory<Program> host, Guid? owner = null)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Developer");
        if (owner.HasValue)
            client.DefaultRequestHeaders.Add("X-Test-Player-Id", owner.Value.ToString());
        return client;
    }
}
