using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallRestEndpointTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Fire_recovers_the_living_party_once_without_moving_or_advancing_the_run()
    {
        factory.ResetDatabase();
        using var hall = SpatialRunHallNavigationEndpointTests.HallHost(factory);
        var clock = new RestClock();
        using var host = hall.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        }));
        var run = await SpatialRunHallNavigationEndpointTests.Start(host, GameEngineApiFactory.TestPlayerId);
        using var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        using var foreign = host.CreateClient();
        foreign.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        foreign.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        using var scoped = host.Services.CreateScope();
        var runs = scoped.ServiceProvider.GetRequiredService<IRunRepository>();
        var journey = (await runs.GetByIdAsync(new RunId(run.Id), default))!;
        journey.PlayerState.SyncFromCombat(38, 0, 3, 0);
        journey.PlayerSnapshot!.Characters.ElementAt(1).UpdateCurrentResources(30, 2);
        journey.PlayerSnapshot!.Characters.ElementAt(2).UpdateCurrentResources(0, 1);
        await runs.UpdateAsync(journey, default);

        var root = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        using var inaccessible = await foreign.GetAsync(root + "/rest");
        inaccessible.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var opened = await owner.PostAsync(root + "/session", null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        var position = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var fire = await owner.GetFromJsonAsync<SpatialHallRestView>(root + "/rest");
        fire!.Used.Should().BeFalse();
        fire.RecoveryPercent.Should().Be(25);
        fire.ApproachCell.Should().Be(new SpatialCell(21, 44));
        var order = new SpatialHallRestOrder(Guid.NewGuid(), fire.RunRevision, position.Revision, position.GeometryRevision);
        using var distant = await owner.PostAsJsonAsync(root + "/rest", order);
        distant.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await distant.Content.ReadAsStringAsync()).Should().Contain("OutOfRange");

        using var approaching = await owner.PostAsJsonAsync(root + "/commands",
            new SpatialPreviewOrder(Guid.NewGuid(), position.RoomInstanceId, position.Revision,
                position.GeometryRevision, fire.ApproachCell, null));
        approaching.StatusCode.Should().Be(HttpStatusCode.OK);
        var walking = (await approaching.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        order = order with { ExpectedMovementRevision = walking.Revision };
        using var moving = await owner.PostAsJsonAsync(root + "/rest", order);
        moving.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await moving.Content.ReadAsStringAsync()).Should().Contain("NotArrived");
        clock.Arrive();

        using var stale = await owner.PostAsJsonAsync(root + "/rest", order with { ExpectedRunRevision = 0 });
        stale.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await stale.Content.ReadAsStringAsync()).Should().Contain("StaleRun");
        using var claim = await owner.PostAsJsonAsync(root + "/rest", order);
        claim.StatusCode.Should().Be(HttpStatusCode.OK, because: await claim.Content.ReadAsStringAsync());
        var result = await claim.Content.ReadFromJsonAsync<JsonElement>();
        var recovered = result.GetProperty("run").Deserialize<RunDto>(JsonSerializerOptions.Web)!;
        result.GetProperty("status").GetString().Should().Be("Rested");
        result.GetProperty("site").GetProperty("used").GetBoolean().Should().BeTrue();
        var party = recovered.Party!.Members.ToArray();
        party[0].CurrentVitality.Should().Be(38 + Quarter(party[0].MaxVitality));
        party[0].Mana.Should().Be(3 + Quarter(party[0].MaxMana!.Value));
        party[1].CurrentVitality.Should().Be(30 + Quarter(party[1].MaxVitality));
        party[1].Mana.Should().Be(2 + Quarter(party[1].MaxMana!.Value));
        party[2].CurrentVitality.Should().Be(0);
        party[2].Mana.Should().Be(1);
        recovered.Revision.Should().Be(journey.Revision + 1);
        recovered.CurrentRoom.CurrentNodeDepth.Should().Be(run.CurrentRoom.CurrentNodeDepth);
        (await runs.GetByIdAsync(new RunId(run.Id), default))!.CurrentRoom.CurrentNodeId.Should().BeNull();

        using var replay = await owner.PostAsJsonAsync(root + "/rest", order);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        var repeated = await replay.Content.ReadFromJsonAsync<JsonElement>();
        repeated.GetProperty("status").GetString().Should().Be("Replayed");
        repeated.GetProperty("run").GetProperty("revision").GetInt64().Should().Be(recovered.Revision);
        using var second = await owner.PostAsJsonAsync(root + "/rest",
            order with { RequestId = Guid.NewGuid(), ExpectedRunRevision = recovered.Revision });
        second.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await second.Content.ReadAsStringAsync()).Should().Contain("Used");
        var same = await owner.GetFromJsonAsync<SpatialPreviewView>(root + "/session");
        same!.LastReachedCell.Should().Be(fire.ApproachCell);
        same.Revision.Should().Be(walking.Revision);
        (await owner.GetFromJsonAsync<SpatialHallRestView>(root + "/rest"))!.Used.Should().BeTrue();

        static int Quarter(int value) => (int)Math.Round(value * .25);
    }

    private sealed class RestClock : TimeProvider
    {
        private DateTimeOffset _time = new(2026, 12, 19, 18, 30, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
