using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallCrackedTrayEndpointTests(GameEngineApiFactory factory)
{
    [Theory]
    [InlineData("help", HallCrackedTrayEffects.Help, 50, true)]
    [InlineData("watch", HallCrackedTrayEffects.Watch, 25, false)]
    [InlineData("report", HallCrackedTrayEffects.Report, 0, true)]
    [InlineData("pass", null, 0, false)]
    public async Task Authentic_choice_is_confirmed_once_without_selecting_a_graph_node_or_paying_early(
        string choice, string? marker, int pending, bool recordsMemory)
    {
        factory.ResetDatabase();
        var clock = new TrayClock();
        using var hall = SpatialRunHallNavigationEndpointTests.HallHost(factory, fourParty: true, navigationClock: clock);
        using var host = hall.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HallSpatialRun:CombatEnabled"] = "true",
            }));
            builder.ConfigureTestServices(SpatialHallPublicGateEndpointTests.PublishPalier);
        });
        var run = await SpatialRunHallNavigationEndpointTests.Start(host, GameEngineApiFactory.TestPlayerId);
        using var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        using var stranger = host.CreateClient();
        stranger.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        stranger.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());
        var root = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        var tray = root + "/encounters/plateau-fele";

        await Expect(stranger.GetAsync(tray), HttpStatusCode.NotFound);
        using var opened = await owner.PostAsync(root + "/session", null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK, because: await opened.Content.ReadAsStringAsync());
        var initial = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var then = await Ok(owner.GetAsync(tray));
        then.GetProperty("state").GetString().Should().Be("Available");
        var encounter = then.GetProperty("encounter");
        encounter.GetProperty("title").GetString().Should().Be("Le plateau fêlé");
        encounter.GetProperty("choices").EnumerateArray().Select(value => value.GetProperty("choiceId").GetString())
            .Should().Equal("help", "watch", "report", "pass");
        var order = new SpatialHallCrackedTrayOrder(Guid.NewGuid(), run.Revision, initial.Revision, initial.GeometryRevision, choice);
        await Expect(owner.PostAsJsonAsync(tray, order), HttpStatusCode.Conflict, "OutOfRange");
        await Expect(owner.PostAsJsonAsync(tray, order with { ChoiceId = "ask" }), HttpStatusCode.BadRequest, "BadRequest");

        var destination = then.GetProperty("approachCell").Deserialize<SpatialCell>(JsonSerializerOptions.Web);
        using var walked = await owner.PostAsJsonAsync(root + "/commands",
            new SpatialPreviewOrder(Guid.NewGuid(), initial.RoomInstanceId, initial.Revision, initial.GeometryRevision, destination, null));
        walked.StatusCode.Should().Be(HttpStatusCode.OK, because: await walked.Content.ReadAsStringAsync());
        var walking = (await walked.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var ready = order with { ExpectedMovementRevision = walking.Revision };
        await Expect(owner.PostAsJsonAsync(tray, ready), HttpStatusCode.Conflict, "NotArrived");
        clock.Arrive();
        await Expect(owner.PostAsJsonAsync(tray, order), HttpStatusCode.Conflict, "StaleMovement");
        await Expect(owner.PostAsJsonAsync(tray, ready with { ExpectedGeometryRevision = ready.ExpectedGeometryRevision + 1 }),
            HttpStatusCode.Conflict, "StaleGeometry");
        await Expect(stranger.PostAsJsonAsync(tray, ready), HttpStatusCode.NotFound);

        var results = await Task.WhenAll(Ok(owner.PostAsJsonAsync(tray, ready)), Ok(owner.PostAsJsonAsync(tray, ready)));
        results.Select(result => result.GetProperty("status").GetString()).Should().BeEquivalentTo(new[] { "Applied", "Replayed" });
        var resultView = results[0].GetProperty("view");
        resultView.GetProperty("runRevision").GetInt64().Should().Be(run.Revision + 1);
        resultView.GetProperty("state").GetString().Should().Be("Resolved");
        resultView.GetProperty("result").GetProperty("choiceId").GetString().Should().Be(choice);
        resultView.GetProperty("encounter").GetProperty("choices").GetArrayLength().Should().Be(0);
        if (choice == "report")
        {
            resultView.GetProperty("result").GetProperty("narrativeFragments").EnumerateArray()
                .Select(line => line.GetProperty("speaker").GetString()).Should().Equal("Le Majordome", "La servante");
        }
        await Expect(owner.PostAsJsonAsync(tray, ready with { ChoiceId = choice == "pass" ? "help" : "pass" }),
            HttpStatusCode.Conflict, "DuplicatePayload");
        await Expect(owner.PostAsJsonAsync(tray, ready with { RequestId = Guid.NewGuid() }),
            HttpStatusCode.Conflict, "Resolved");

        var reloaded = await Ok(owner.GetAsync(tray));
        reloaded.GetProperty("result").GetProperty("choiceId").GetString().Should().Be(choice);
        using var scope = host.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var aggregate = (await repository.GetByIdAsync(new RunId(run.Id), default))!;
        aggregate.CurrentRoom.CurrentNodeId.Should().BeNull();
        aggregate.CurrentRoom.Nodes.Select(node => node.Id.Value).Should().BeEquivalentTo(run.CurrentRoom.Nodes.Select(node => node.Id));
        aggregate.CurrentRoomId.Value.Should().Be(run.CurrentRoom.Id);
        HallCrackedTrayEffects.DeferredPalaceShards(aggregate).Should().Be(pending);
        if (marker is not null) aggregate.MemoryFragments.Should().Contain(marker);
        var db = scope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
        var events = await db.OutboxMessages.ToListAsync();
        if (recordsMemory)
        {
            var outbox = events.Should().ContainSingle().Which;
            outbox.Type.Should().Be(nameof(ServantRelationshipFactIntegrationEvent));
            var fact = JsonSerializer.Deserialize<ServantRelationshipFactIntegrationEvent>(outbox.PayloadJson)!;
            fact.Should().Be(new ServantRelationshipFactIntegrationEvent(run.Id, run.PlayerId, choice, clock.GetUtcNow()));
        }
        else events.Should().BeEmpty();

        var after = (await owner.GetFromJsonAsync<SpatialPreviewView>(root + "/session"))!;
        after.Revision.Should().Be(ready.ExpectedMovementRevision);
        after.BroochStage.Should().Be(SpatialBroochStages.Unoffered);
        after.InteractionRevision.Should().Be(0);

        if (pending == 0) return;
        // These are the real Hall commands, not a balance mutation or a mocked departure.
        var gate = await Ok(owner.GetAsync(root + "/gate"));
        var atRegistry = await Walk(after, GateCell(gate, "registry"));
        var signed = await Ok(owner.PostAsJsonAsync(root + "/gate", GateOrder("Sign", aggregate.Revision, atRegistry)));
        var atPost = await Walk(atRegistry, GateCell(gate, "post"));
        var presented = await Ok(owner.PostAsJsonAsync(root + "/gate",
            GateOrder("Present", signed.GetProperty("view").GetProperty("runRevision").GetInt64(), atPost)));
        var threshold = await Walk(atPost, GateCell(gate, "threshold"));
        var revision = presented.GetProperty("view").GetProperty("runRevision").GetInt64();
        var duelPath = root + "/encounters/himlit";
        var started = await Ok(owner.PostAsJsonAsync(duelPath + "/start",
            new SpatialHallStartOrder(Guid.NewGuid(), revision, threshold.Revision, threshold.GeometryRevision)));
        var duelId = started.GetProperty("combatId").GetGuid();
        var battle = await Ok(owner.GetAsync(duelPath + "/battle"));
        for (var turn = 0; turn < 4; turn++)
        {
            var next = await Ok(owner.PostAsJsonAsync(duelPath + "/turns", new
            {
                requestId = Guid.NewGuid(),
                combatId = duelId,
                expectedRunRevision = battle.GetProperty("runRevision").GetInt64(),
                actingCombatantId = battle.GetProperty("combat").GetProperty("activeCombatantId").GetGuid(),
                action = "EndTurn",
            }));
            battle = next.GetProperty("view");
        }

        battle.GetProperty("encounterState").GetString().Should().Be("ScriptedDefeat");
        var ack = new SpatialHallDepartureOrder(Guid.NewGuid(), duelId, battle.GetProperty("runRevision").GetInt64());
        (await Ok(owner.PostAsJsonAsync(duelPath + "/departure", ack))).GetProperty("status").GetString().Should().Be("Applied");
        (await Ok(owner.PostAsJsonAsync(duelPath + "/departure", ack))).GetProperty("status").GetString().Should().Be("Replayed");
        var credits = await db.OutboxMessages.AsNoTracking()
            .Where(item => item.Type == nameof(ServantPalierPalaceShardsIntegrationEvent)).ToListAsync();
        var credit = credits.Should().ContainSingle().Which;
        credit.Id.Should().Be(run.Id);
        JsonSerializer.Deserialize<ServantPalierPalaceShardsIntegrationEvent>(credit.PayloadJson)
            .Should().Be(new ServantPalierPalaceShardsIntegrationEvent(run.Id, run.PlayerId, pending));

        async Task<SpatialPreviewView> Walk(SpatialPreviewView from, SpatialCell cell)
        {
            var projected = await Ok(owner.PostAsJsonAsync(root + "/commands",
                new SpatialPreviewOrder(Guid.NewGuid(), from.RoomInstanceId, from.Revision, from.GeometryRevision, cell, null)));
            clock.Arrive();
            return projected.Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;
        }

        static SpatialCell GateCell(JsonElement gate, string key) =>
            gate.GetProperty(key).GetProperty("approachCell").Deserialize<SpatialCell>(JsonSerializerOptions.Web);

        static object GateOrder(string action, long expectedRunRevision, SpatialPreviewView view) => new
        {
            requestId = Guid.NewGuid(), expectedRunRevision, expectedMovementRevision = view.Revision,
            expectedGeometryRevision = view.GeometryRevision, action,
        };
    }

    private static async Task<JsonElement> Ok(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task Expect(Task<HttpResponseMessage> request, HttpStatusCode status, string? code = null)
    {
        using var response = await request;
        response.StatusCode.Should().Be(status, because: await response.Content.ReadAsStringAsync());
        if (code is not null)
        {
            var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
            payload.GetProperty("code").GetString().Should().Be(code);
        }
    }

    private sealed class TrayClock : TimeProvider
    {
        private DateTimeOffset _time = DateTimeOffset.Parse("2026-12-19T19:00:00Z");
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
