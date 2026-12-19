using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.Palace;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunPalaceDiscoveryTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Discoveries_are_arrived_once_per_real_room_and_combat_scope_does_not_follow_to_Palier()
    {
        factory.ResetDatabase();
        var clock = new DiscoveryClock();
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
        using var anonymous = host.CreateClient();
        var scope = new SpatialRunScope(run.PlayerId, run.Id, run.CurrentRoom.Id);

        using var unauthenticated = await anonymous.GetAsync(Space(scope.RoomId) + "/palace");
        unauthenticated.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var initial = (await Read(scope))!;
        initial.Sites.Should().HaveCount(2).And.OnlyContain(site => !site.Discovered);
        initial.Ambience.Offers.Should().NotContain(offer => offer.Id == "hallTalk");
        (await Read(scope with { OwnerId = Guid.NewGuid() })).Should().BeNull();
        (await Read(scope with { RoomId = Guid.NewGuid() })).Should().BeNull();
        var first = initial.Sites[0];
        var order = new SpatialPalaceDiscoveryOrder(Guid.NewGuid(), initial.RunRevision, 0, 1, first.Landmark);
        (await Inspect(scope, order)).Status.Should().Be(SpatialPalaceDiscoveryStatus.NotArrived);
        (await Inspect(scope with { OwnerId = Guid.NewGuid() }, order)).Status.Should().Be(SpatialPalaceDiscoveryStatus.NotFound);

        var hallPath = Space(scope.RoomId);
        var position = (await Ok(owner.PostAsync(hallPath + "/session", null))).Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;
        (await Inspect(scope, order)).Status.Should().Be(SpatialPalaceDiscoveryStatus.OutOfRange);
        var walking = await Move(hallPath, position, first.Cell);
        var ready = order with { ExpectedMovementRevision = walking.Revision };
        (await Inspect(scope, ready)).Status.Should().Be(SpatialPalaceDiscoveryStatus.NotArrived);
        clock.Arrive();
        (await Read(scope))!.Sites.Should().OnlyContain(site => !site.Discovered);
        (await Inspect(scope, order)).Status.Should().Be(SpatialPalaceDiscoveryStatus.StaleMovement);
        (await Inspect(scope, ready with { ExpectedGeometryRevision = 2 })).Status.Should().Be(SpatialPalaceDiscoveryStatus.StaleGeometry);
        var repeats = await Task.WhenAll(Inspect(scope, ready), Inspect(scope, ready));
        repeats.Select(result => result.Status).Should().BeEquivalentTo(new[] { SpatialPalaceDiscoveryStatus.Applied, SpatialPalaceDiscoveryStatus.Replayed });
        var firstView = repeats[0].View!;
        firstView.Ambience.Offers.Should().Contain(offer => offer.Id == "hallTalk");
        (await Inspect(scope, ready with { Landmark = SpatialPalaceLandmark.Second })).Status.Should().Be(SpatialPalaceDiscoveryStatus.DuplicatePayload);
        (await Inspect(scope, ready with { RequestId = Guid.NewGuid() })).Status.Should().Be(SpatialPalaceDiscoveryStatus.Discovered);
        var second = initial.Sites[1];
        var atSecond = await Walk(hallPath, walking, second.Cell);
        var secondResult = await Inspect(scope, new(Guid.NewGuid(), firstView.RunRevision, atSecond.Revision, atSecond.GeometryRevision, second.Landmark));
        secondResult.Status.Should().Be(SpatialPalaceDiscoveryStatus.Applied);
        var hallView = (await Read(scope))!;
        hallView.Sites.Should().OnlyContain(site => site.Discovered);
        hallView.RunRevision.Should().Be(initial.RunRevision + 2);

        var accept = new SpatialPalaceChoiceOrder(Guid.NewGuid(), hallView.RunRevision, atSecond.Revision,
            atSecond.GeometryRevision, "start", "accept");
        (await Choose(scope, accept with { OfferId = "end", ChoiceId = "read" })).Status.Should().Be(SpatialPalaceChoiceStatus.NotOffered);
        (await Choose(scope with { OwnerId = Guid.NewGuid() }, accept)).Status.Should().Be(SpatialPalaceChoiceStatus.NotFound);
        var accepted = await Choose(scope, accept);
        accepted.Status.Should().Be(SpatialPalaceChoiceStatus.Applied);
        accepted.Ambience!.History.Should().HaveCount(1);
        (await Choose(scope, accept)).Status.Should().Be(SpatialPalaceChoiceStatus.Replayed);
        (await Choose(scope, accept with { ChoiceId = "decline" })).Status.Should().Be(SpatialPalaceChoiceStatus.DuplicatePayload);

        var gate = await Ok(owner.GetAsync(hallPath + "/gate"));
        var atRegistry = await Walk(hallPath, atSecond, Cell(gate, "registry"));
        var signed = await Ok(owner.PostAsJsonAsync(hallPath + "/gate", Gate("Sign", accepted.RunRevision!.Value, atRegistry)));
        var atPost = await Walk(hallPath, atRegistry, Cell(gate, "post"));
        var presented = await Ok(owner.PostAsJsonAsync(hallPath + "/gate", Gate("Present", Revision(signed), atPost)));
        var threshold = await Walk(hallPath, atPost, Cell(gate, "threshold"));
        var duelPath = hallPath + "/encounters/himlit";
        var started = await Ok(owner.PostAsJsonAsync(duelPath + "/start",
            new SpatialHallStartOrder(Guid.NewGuid(), Revision(presented), threshold.Revision, threshold.GeometryRevision)));
        var combatId = started.GetProperty("combatId").GetGuid();
        var busy = await Inspect(scope, new(Guid.NewGuid(), Revision(presented) + 1, threshold.Revision, threshold.GeometryRevision, first.Landmark));
        busy.Status.Should().Be(SpatialPalaceDiscoveryStatus.Discovered); // Discovery receipt is stable through combat.
        var battle = await Ok(owner.GetAsync(duelPath + "/battle"));
        for (var index = 0; index < 4; index++)
        {
            var next = await Ok(owner.PostAsJsonAsync(duelPath + "/turns", new
            {
                requestId = Guid.NewGuid(), combatId,
                expectedRunRevision = battle.GetProperty("runRevision").GetInt64(),
                actingCombatantId = battle.GetProperty("combat").GetProperty("activeCombatantId").GetGuid(),
                action = "EndTurn",
            }));
            battle = next.GetProperty("view");
        }

        battle.GetProperty("encounterState").GetString().Should().Be("ScriptedDefeat");
        var departed = await Ok(owner.PostAsJsonAsync(duelPath + "/departure",
            new SpatialHallDepartureOrder(Guid.NewGuid(), combatId, battle.GetProperty("runRevision").GetInt64())));
        var roomId = departed.GetProperty("view").GetProperty("destinationRoomId").GetGuid();
        (await Read(scope)).Should().BeNull();
        (await Inspect(scope, ready)).Status.Should().Be(SpatialPalaceDiscoveryStatus.NotFound);

        var palierScope = scope with { RoomId = roomId };
        var palierView = (await Read(palierScope))!;
        palierView.Ambience.Theme.Should().Be(hallView.Ambience.Theme);
        palierView.Ambience.Intensity.Should().Be(hallView.Ambience.Intensity);
        palierView.Ambience.History.Should().Equal(accepted.Ambience!.History);
        palierView.Ambience.Offers.Should().NotContain(offer => offer.Id == "landingTalk");
        palierView.Sites.Should().OnlyContain(site => !site.Discovered);
        using (var independent = host.Services.CreateScope())
        {
            var combat = independent.ServiceProvider.GetRequiredService<ISpatialRunCombatTransaction>();
            (await combat.ExecuteAsync(palierScope, (_, _, _) => Task.FromResult("must not run"), default)).Should().BeNull();
        }

        var palierPath = Space(roomId);
        var arrival = (await owner.GetFromJsonAsync<SpatialPreviewView>(palierPath + "/session"))!;
        var palierWalk = await Walk(palierPath, arrival, palierView.Sites[1].Cell);
        var inspected = await Inspect(palierScope,
            new(Guid.NewGuid(), palierView.RunRevision, palierWalk.Revision, palierWalk.GeometryRevision, palierView.Sites[1].Landmark));
        inspected.Status.Should().Be(SpatialPalaceDiscoveryStatus.Applied);
        inspected.View!.Ambience.Offers.Should().Contain(offer => offer.Id == "landingTalk");
        (await Read(palierScope))!.Sites.Count(site => site.Discovered).Should().Be(1);

        var echo = inspected.View.Ambience;
        var revision = inspected.View.RunRevision;
        if (echo.Offers.Any(offer => offer.Id == "late"))
        {
            var leave = await Choose(palierScope, new(Guid.NewGuid(), revision, palierWalk.Revision, palierWalk.GeometryRevision, "late", "leave"));
            leave.Status.Should().Be(SpatialPalaceChoiceStatus.Applied);
            revision = leave.RunRevision!.Value;
        }
        var finish = new SpatialPalaceChoiceOrder(Guid.NewGuid(), revision, palierWalk.Revision, palierWalk.GeometryRevision, "end", "read");
        var final = await Task.WhenAll(Choose(palierScope, finish), Choose(palierScope, finish));
        final.Select(result => result.Status).Should().BeEquivalentTo(new[] { SpatialPalaceChoiceStatus.Applied, SpatialPalaceChoiceStatus.Replayed });
        var complete = (await Read(palierScope))!;
        complete.Ambience.Offers.Should().NotContain(offer => offer.Id == "end");
        complete.Ambience.History[0].Should().Be(accepted.Ambience.History[0]);
        using (var independent = host.Services.CreateScope())
        {
            var db = independent.ServiceProvider.GetRequiredService<GameEngineDbContext>();
            var memory = (await db.OutboxMessages.Where(message => message.Type == nameof(PalaceMemoryIntegrationEvent)).ToListAsync())
                .Should().ContainSingle().Which;
            JsonSerializer.Deserialize<PalaceMemoryIntegrationEvent>(memory.PayloadJson).Should()
                .Be(new PalaceMemoryIntegrationEvent(run.Id, run.PlayerId, complete.Ambience.Theme));
        }

        // The legacy action is never authorized for a spatial traverse.
        using var legacy = await owner.PostAsJsonAsync($"/api/v2/runs/{run.Id}/palace/interactions",
            new { roomId, requestId = Guid.NewGuid(), expectedRevision = inspected.View.RunRevision, offerId = "landingTalk", choiceId = "listen" });
        legacy.StatusCode.Should().Be(HttpStatusCode.Conflict);

        async Task<SpatialPalaceDiscoveryView?> Read(SpatialRunScope target)
        {
            using var response = await For(target).GetAsync(Space(target.RoomId) + "/palace");
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
            response.Headers.CacheControl!.NoStore.Should().BeTrue();
            return ReadView(await response.Content.ReadFromJsonAsync<JsonElement>());
        }

        async Task<SpatialPalaceDiscoveryResult> Inspect(SpatialRunScope target, SpatialPalaceDiscoveryOrder command)
        {
            using var response = await For(target).PostAsJsonAsync(Space(target.RoomId) + "/palace/discoveries", new
            {
                command.RequestId, command.ExpectedRunRevision, command.ExpectedMovementRevision,
                command.ExpectedGeometryRevision, Landmark = command.Landmark.ToString(),
            });
            if (response.StatusCode == HttpStatusCode.NotFound) return new(SpatialPalaceDiscoveryStatus.NotFound);
            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
            var wire = await response.Content.ReadFromJsonAsync<JsonElement>();
            var status = wire.GetProperty(response.IsSuccessStatusCode ? "status" : "code").GetString()!;
            var view = wire.TryGetProperty("view", out var value) && value.ValueKind == JsonValueKind.Object ? ReadView(value) : null;
            return new(Enum.Parse<SpatialPalaceDiscoveryStatus>(status), view);
        }

        async Task<SpatialPalaceChoiceResult> Choose(SpatialRunScope target, SpatialPalaceChoiceOrder command)
        {
            using var response = await For(target).PostAsJsonAsync(Space(target.RoomId) + "/palace/choices", command);
            if (response.StatusCode == HttpStatusCode.NotFound) return new(SpatialPalaceChoiceStatus.NotFound);
            response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
            var wire = await response.Content.ReadFromJsonAsync<JsonElement>();
            var status = wire.GetProperty(response.IsSuccessStatusCode ? "status" : "code").GetString()!;
            return new(Enum.Parse<SpatialPalaceChoiceStatus>(status), wire.GetProperty("runRevision").Deserialize<long?>(),
                wire.GetProperty("ambience").Deserialize<PalaceView>(JsonSerializerOptions.Web));
        }

        HttpClient For(SpatialRunScope target) => target.OwnerId == run.PlayerId ? owner : stranger;

        static SpatialPalaceDiscoveryView ReadView(JsonElement wire) => new(wire.GetProperty("runRevision").GetInt64(),
            wire.GetProperty("sites").EnumerateArray().Select(site => new SpatialPalaceDiscoverySite(
                Enum.Parse<SpatialPalaceLandmark>(site.GetProperty("landmark").GetString()!),
                site.GetProperty("cell").Deserialize<SpatialCell>(JsonSerializerOptions.Web),
                site.GetProperty("range").GetDouble(), site.GetProperty("discovered").GetBoolean())).ToArray(),
            wire.GetProperty("ambience").Deserialize<PalaceView>(JsonSerializerOptions.Web)!);

        string Space(Guid room) => $"/api/v2/runs/{run.Id}/rooms/{room}/spatial";
        async Task<SpatialPreviewView> Move(string path, SpatialPreviewView from, SpatialCell cell) =>
            (await Ok(owner.PostAsJsonAsync(path + "/commands",
                new SpatialPreviewOrder(Guid.NewGuid(), from.RoomInstanceId, from.Revision, from.GeometryRevision, cell, null))))
            .Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;

        async Task<SpatialPreviewView> Walk(string path, SpatialPreviewView from, SpatialCell cell)
        {
            var next = await Move(path, from, cell);
            clock.Arrive();
            return next;
        }
    }

    private static async Task<JsonElement> Ok(Task<HttpResponseMessage> request)
    {
        using var response = await request;
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static long Revision(JsonElement result) => result.GetProperty("view").GetProperty("runRevision").GetInt64();

    private static SpatialCell Cell(JsonElement gate, string site) =>
        gate.GetProperty(site).GetProperty("approachCell").Deserialize<SpatialCell>(JsonSerializerOptions.Web);

    private static object Gate(string action, long expectedRunRevision, SpatialPreviewView session) => new
    {
        requestId = Guid.NewGuid(), expectedRunRevision, expectedMovementRevision = session.Revision,
        expectedGeometryRevision = session.GeometryRevision, action,
    };

    private sealed class DiscoveryClock : TimeProvider
    {
        private DateTimeOffset _time = DateTimeOffset.Parse("2026-12-19T19:00:00Z");
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
