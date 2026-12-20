using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.UnitTests.Common;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialHallPublicGateEndpointTests(GameEngineApiFactory factory)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task True_spatial_Hall_can_only_depart_after_the_real_duel_and_a_published_Palier(bool publishPalier)
    {
        factory.ResetDatabase();
        var clock = new GateClock();
        using var hall = SpatialRunHallNavigationEndpointTests.HallHost(factory, fourParty: true, navigationClock: clock);
        using var host = hall.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HallSpatialRun:CombatEnabled"] = "true",
            }));
            if (publishPalier) builder.ConfigureTestServices(PublishPalier);
        });
        var run = await SpatialRunHallNavigationEndpointTests.Start(host, GameEngineApiFactory.TestPlayerId);
        using var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        using var stranger = host.CreateClient();
        stranger.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        stranger.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());
        using var anonymous = host.CreateClient();
        var hallPath = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        var duelPath = hallPath + "/encounters/himlit";

        using var privateGate = await stranger.GetAsync(hallPath + "/gate");
        privateGate.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var noCredentials = await anonymous.GetAsync(hallPath + "/gate");
        noCredentials.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var missing = await owner.PostAsJsonAsync(hallPath + "/gate", new { requestId = Guid.NewGuid(), action = "Sign" });
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var opened = await owner.PostAsync(hallPath + "/session", null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK, because: await opened.Content.ReadAsStringAsync());
        var position = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        using var gateResponse = await owner.GetAsync(hallPath + "/gate");
        gateResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: await gateResponse.Content.ReadAsStringAsync());
        gateResponse.Headers.CacheControl!.NoStore.Should().BeTrue();
        var gate = await gateResponse.Content.ReadFromJsonAsync<JsonElement>();
        gate.GetProperty("stage").GetString().Should().Be("Uncommitted");
        gate.GetProperty("hasClearance").GetBoolean().Should().BeFalse();
        var early = new SpatialHallStartOrder(Guid.NewGuid(), run.Revision, position.Revision, position.GeometryRevision);
        await Expect(owner.PostAsJsonAsync(duelPath + "/start", early), HttpStatusCode.Conflict, "ClearanceRequired");

        var atRegistry = await Walk(position, Cell(gate, "registry"));
        var registered = await Ok(owner.PostAsJsonAsync(hallPath + "/gate", MoveAuthorized("Sign", run.Revision, atRegistry)));
        registered.GetProperty("status").GetString().Should().Be("Applied");
        registered.GetProperty("view").GetProperty("stage").GetString().Should().Be("PassSigned");
        var atPost = await Walk(atRegistry, Cell(gate, "post"));
        var presented = await Ok(owner.PostAsJsonAsync(hallPath + "/gate",
            MoveAuthorized("Present", Revision(registered), atPost)));
        presented.GetProperty("view").GetProperty("hasClearance").GetBoolean().Should().BeTrue();
        presented.GetProperty("view").GetProperty("stage").GetString().Should().Be("PassPresented");
        var atThreshold = await Walk(atPost, Cell(gate, "threshold"));
        var startBody = new SpatialHallStartOrder(Guid.NewGuid(), Revision(presented), atThreshold.Revision,
            atThreshold.GeometryRevision);
        if (!publishPalier)
        {
            await Expect(owner.PostAsJsonAsync(duelPath + "/start", startBody), HttpStatusCode.Conflict, "PalierUnavailable");
            await Expect(owner.GetAsync(duelPath + "/battle"), HttpStatusCode.NotFound);
            return;
        }

        var started = await Ok(owner.PostAsJsonAsync(duelPath + "/start", startBody));
        var combatId = started.GetProperty("combatId").GetGuid();
        var battle = await Ok(owner.GetAsync(duelPath + "/battle"));
        battle.GetProperty("combat").GetProperty("canFlee").GetBoolean().Should().BeFalse();
        await Expect(owner.PostAsJsonAsync(duelPath + "/departure",
            new SpatialHallDepartureOrder(Guid.NewGuid(), combatId, battle.GetProperty("runRevision").GetInt64())),
            HttpStatusCode.Conflict, "DuelNotReady");
        await Expect(stranger.GetAsync(duelPath + "/battle"), HttpStatusCode.NotFound);
        for (var index = 0; index < 4; index++)
        {
            var acting = battle.GetProperty("combat").GetProperty("activeCombatantId").GetGuid();
            var turnBody = new { requestId = Guid.NewGuid(), combatId,
                expectedRunRevision = battle.GetProperty("runRevision").GetInt64(), actingCombatantId = acting, action = "EndTurn" };
            var applied = await Ok(owner.PostAsJsonAsync(duelPath + "/turns", turnBody));
            battle = applied.GetProperty("view");
            if (index == 3)
                applied.GetProperty("events").EnumerateArray().Should().Contain(evt =>
                    evt.GetProperty("kind").GetString() == "HimlitRewriteComplete");
        }

        var reloaded = await Ok(owner.GetAsync(duelPath + "/battle"));
        reloaded.GetProperty("encounterState").GetString().Should().Be("ScriptedDefeat");
        reloaded.GetProperty("combat").GetProperty("status").GetString().Should().Be("ScriptedDefeat");
        var order = new SpatialHallDepartureOrder(Guid.NewGuid(), combatId, reloaded.GetProperty("runRevision").GetInt64());
        var departed = await Ok(owner.PostAsJsonAsync(duelPath + "/departure", order));
        departed.GetProperty("status").GetString().Should().Be("Applied");
        var roomId = departed.GetProperty("view").GetProperty("destinationRoomId").GetGuid();
        var replay = await Ok(owner.PostAsJsonAsync(duelPath + "/departure", order));
        replay.GetProperty("status").GetString().Should().Be("Replayed");
        replay.GetProperty("view").GetProperty("destinationRoomId").GetGuid().Should().Be(roomId);
        await Expect(owner.GetAsync(duelPath + "/battle"), HttpStatusCode.NotFound);
        var saved = (await owner.GetFromJsonAsync<GetRunByIdResponse>($"/api/v2/runs/{run.Id}"))!.Run;
        saved.CurrentRoom.CatalogRoomKey.Should().Be(Room.PalierCatalogKey);
        saved.ExplorationMode.Should().Be("spatial");
        var palierPath = $"/api/v2/runs/{run.Id}/rooms/{roomId}/spatial/session";
        var arrival = (await owner.GetFromJsonAsync<SpatialPreviewView>(palierPath))!;
        arrival.LayoutKey.Should().Be(ISpatialRunPalierArrivalPreparation.LayoutKey);
        arrival.LastReachedCell.Should().Be(new SpatialCell(48, 72));

        async Task<SpatialPreviewView> Walk(SpatialPreviewView from, SpatialCell target)
        {
            using var moved = await owner.PostAsJsonAsync(hallPath + "/commands",
                new SpatialPreviewOrder(Guid.NewGuid(), from.RoomInstanceId, from.Revision, from.GeometryRevision, target, null));
            moved.StatusCode.Should().Be(HttpStatusCode.OK, because: await moved.Content.ReadAsStringAsync());
            clock.Arrive();
            return (await moved.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        }
    }

    internal static void PublishPalier(IServiceCollection services)
    {
        var catalog = (StubCatalogContentGateway)services.Last(registration =>
            registration.ServiceType == typeof(ICatalogContentGateway)).ImplementationInstance!;
        var hall = catalog.RoomDefinitions.Single(room => room.Key == Room.HallCatalogKey);
        catalog.RoomDefinitions =
        [
            hall with { ReachableRoomKeys = [Room.PalierCatalogKey] },
            hall with { Key = Room.PalierCatalogKey, DisplayName = "Palier", MinDepth = 1, IsWorldEntryRoom = false }
        ];
    }

    private static object MoveAuthorized(string action, long expectedRunRevision, SpatialPreviewView session) => new
    {
        requestId = Guid.NewGuid(), expectedRunRevision, expectedMovementRevision = session.Revision,
        expectedGeometryRevision = session.GeometryRevision, action,
    };

    private static SpatialCell Cell(JsonElement gate, string site) =>
        gate.GetProperty(site).GetProperty("approachCell").Deserialize<SpatialCell>(JsonSerializerOptions.Web);

    private static long Revision(JsonElement result) => result.GetProperty("view").GetProperty("runRevision").GetInt64();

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

    private sealed class GateClock : TimeProvider
    {
        private DateTimeOffset _time = DateTimeOffset.Parse("2026-12-19T19:00:00Z");
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
