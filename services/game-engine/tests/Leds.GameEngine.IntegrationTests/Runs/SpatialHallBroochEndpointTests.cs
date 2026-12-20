using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialHallBroochEndpointTests(GameEngineApiFactory factory)
{
    private const string Base = "/api/v2/hall-spatial-preview";
    private static readonly SpatialCell Servant = new(33, 62);
    private static readonly SpatialCell Console = new(65, 28);

    [Fact]
    public async Task Can_return_to_the_servant_after_reopening_the_same_room_without_automatic_actions()
    {
        factory.ResetDatabase();
        var time = new PreviewTime();
        var owner = Guid.NewGuid();
        Guid room;

        using (var host = Configure(time))
        using (var client = CreateClient(host, owner))
        {
            var state = await Open(client);
            room = state.Room;
            state.Stage.Should().Be("unoffered");
            (await Act(client, state, "accept")).Should().Be(HttpStatusCode.UnprocessableEntity);

            await Walk(client, state, Servant);
            var enRoute = await Read(client, room);
            (await Act(client, enRoute, "accept")).Should().Be(HttpStatusCode.Conflict);

            time.Arrive();
            state = await Read(client, room);
            state.Stage.Should().Be("unoffered");

            var accept = ActionBody(state, "accept");
            using var stranger = CreateClient(host, Guid.NewGuid());
            using var foreignOffer = await PostAction(stranger, state, accept);
            foreignOffer.StatusCode.Should().Be(HttpStatusCode.NotFound);

            var replies = await Task.WhenAll(PostAction(client, state, accept), PostAction(client, state, accept));
            using var first = replies[0];
            using var second = replies[1];
            first.StatusCode.Should().Be(HttpStatusCode.OK, because: await first.Content.ReadAsStringAsync());
            second.StatusCode.Should().Be(HttpStatusCode.OK);
            (await second.Content.ReadAsStringAsync()).Should().Be(await first.Content.ReadAsStringAsync());
            state = await State(first);
            state.Stage.Should().Be("looking");
            state.InteractionRevision.Should().Be(1);
            state.MovementRevision.Should().Be(1);

            await Walk(client, state, Console);
            time.Arrive();
            state = await Read(client, room);
            state.Stage.Should().Be("looking");

            using var take = await PostAction(client, state, ActionBody(state, "take"));
            take.StatusCode.Should().Be(HttpStatusCode.OK, because: await take.Content.ReadAsStringAsync());
            state = await State(take);
            state.Stage.Should().Be("found");
            state.InteractionRevision.Should().Be(2);

            (await Act(client, state, "return")).Should().Be(HttpStatusCode.UnprocessableEntity);
        }

        using var resumedHost = Configure(time);
        using var resumed = CreateClient(resumedHost, owner);
        var found = await Open(resumed);
        found.Room.Should().Be(room);
        found.Stage.Should().Be("found");
        await Walk(resumed, found, Servant);
        time.Arrive();
        var back = await Read(resumed, room);
        back.Stage.Should().Be("found");
        using var handed = await PostAction(resumed, back, ActionBody(back, "return"));
        handed.StatusCode.Should().Be(HttpStatusCode.OK, because: await handed.Content.ReadAsStringAsync());
        var returned = await State(handed);
        returned.Stage.Should().Be("returned");
        returned.InteractionRevision.Should().Be(3);
        (await Act(resumed, returned, "return")).Should().Be(HttpStatusCode.Conflict);
        (await Read(resumed, room)).Should().Be(returned);
    }

    [Fact]
    public async Task Declining_closes_the_offer_and_does_not_make_the_brooch_collectable()
    {
        factory.ResetDatabase();
        var time = new PreviewTime();
        using var host = Configure(time);
        using var client = CreateClient(host, Guid.NewGuid());
        var state = await Open(client);
        await Walk(client, state, Servant);
        time.Arrive();
        state = await Read(client, state.Room);
        var body = ActionBody(state, "decline");
        using var decision = await PostAction(client, state, body);
        decision.StatusCode.Should().Be(HttpStatusCode.OK, because: await decision.Content.ReadAsStringAsync());
        var declined = await State(decision);
        declined.Stage.Should().Be("declined");
        using var changedReceipt = await PostAction(client, declined, body with { Action = "accept" });
        changedReceipt.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await changedReceipt.Content.ReadAsStringAsync()).Should().Contain("duplicate_payload");
        (await Act(client, declined, "accept")).Should().Be(HttpStatusCode.Conflict);
        await Walk(client, declined, Console);
        time.Arrive();
        state = await Read(client, declined.Room);
        (await Act(client, state, "take")).Should().Be(HttpStatusCode.Conflict);
        (await Read(client, state.Room)).Should().Be(state);
    }

    private WebApplicationFactory<Program> Configure(TimeProvider time) => factory.WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["HallSpatialPreview:Enabled"] = "true" }));
        builder.ConfigureServices(services => services.AddSingleton(time));
    });

    private static HttpClient CreateClient(WebApplicationFactory<Program> host, Guid owner)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Developer");
        client.DefaultRequestHeaders.Add("X-Test-Player-Id", owner.ToString());
        return client;
    }

    private static async Task<PreviewState> Open(HttpClient client)
    {
        using var response = await client.PostAsync($"{Base}/session", content: null);
        return await State(response);
    }

    private static async Task<PreviewState> Read(HttpClient client, Guid room)
    {
        using var response = await client.GetAsync($"{Base}/session/{room}");
        return await State(response);
    }

    private static async Task Walk(HttpClient client, PreviewState state, SpatialCell cell)
    {
        using var response = await client.PostAsJsonAsync($"{Base}/commands", new SpatialPreviewOrder(
            Guid.NewGuid(), state.Room, state.MovementRevision, state.GeometryRevision, cell, null));
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
    }

    private static BroochRequest ActionBody(PreviewState state, string action) =>
        new(Guid.NewGuid(), state.Room, state.MovementRevision, state.GeometryRevision, state.InteractionRevision, action);

    private static Task<HttpResponseMessage> PostAction(HttpClient client, PreviewState state, BroochRequest body) =>
        client.PostAsJsonAsync($"{Base}/session/{state.Room}/interactions", body);

    private static async Task<HttpStatusCode> Act(HttpClient client, PreviewState state, string action)
    {
        using var response = await PostAction(client, state, ActionBody(state, action));
        return response.StatusCode;
    }

    private static async Task<PreviewState> State(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return new(json.GetProperty("roomInstanceId").GetGuid(), json.GetProperty("revision").GetInt64(),
            json.GetProperty("geometryRevision").GetInt32(), json.GetProperty("interactionRevision").GetInt64(),
            json.GetProperty("broochStage").GetString()!);
    }

    private sealed record PreviewState(Guid Room, long MovementRevision, int GeometryRevision,
        long InteractionRevision, string Stage);
    private sealed record BroochRequest(Guid RequestId, Guid RoomInstanceId, long ExpectedRevision,
        int ExpectedGeometryRevision, long ExpectedInteractionRevision, string Action);

    private sealed class PreviewTime : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Arrive() => _now += TimeSpan.FromMinutes(1);
    }
}
