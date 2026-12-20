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
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallCachesEndpointTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Authored_floor_caches_survive_reload_and_each_stage_one_exact_credit()
    {
        factory.ResetDatabase();
        var clock = new CacheClock();
        using var host = SpatialRunHallNavigationEndpointTests.HallHost(factory, navigationClock: clock);
        var run = await SpatialRunHallNavigationEndpointTests.Start(host, GameEngineApiFactory.TestPlayerId);
        using var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        using var stranger = host.CreateClient();
        stranger.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        stranger.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        var root = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        var path = root + "/hall-caches";
        await Expect(stranger.GetAsync(path), HttpStatusCode.NotFound);
        await Expect(owner.GetAsync($"/api/v2/runs/{run.Id}/rooms/{Guid.NewGuid()}/spatial/hall-caches"), HttpStatusCode.NotFound);

        var initial = await Ok(owner.GetAsync(path));
        var entries = initial.GetProperty("caches").EnumerateArray().ToArray();
        entries.Length.Should().BeInRange(2, 5);
        entries.Select(Cell).Should().OnlyHaveUniqueItems();
        entries.Select(Id).Should().OnlyHaveUniqueItems();
        entries.Should().OnlyContain(entry => entry.GetProperty("state").GetString() == "Available"
            && entry.GetProperty("amount").GetInt32() == 15 && entry.GetProperty("range").GetDouble() == 0.75);
        var repeated = await Ok(owner.GetAsync(path));
        repeated.GetRawText().Should().Be(initial.GetRawText());

        var primary = path + "/" + Id(entries[0]) + "/collect";
        var secondary = path + "/" + Id(entries[1]) + "/collect";
        var beforeOpen = new SpatialHallCacheOrder(Guid.NewGuid(), run.Revision, 0, 1);
        await Expect(owner.PostAsJsonAsync(primary, beforeOpen), HttpStatusCode.Conflict, "NotArrived");
        await Expect(owner.PostAsJsonAsync(path + "/inventee/collect", beforeOpen), HttpStatusCode.NotFound);

        var opened = (await Ok(owner.PostAsync(root + "/session", null))).Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;
        var beforeWalk = beforeOpen with { ExpectedMovementRevision = opened.Revision, ExpectedGeometryRevision = opened.GeometryRevision };
        await Expect(owner.PostAsJsonAsync(primary, beforeWalk), HttpStatusCode.Conflict, "OutOfRange");
        var firstWalk = await Walk(opened, Cell(entries[0]));
        var first = beforeWalk with { ExpectedMovementRevision = firstWalk.Revision };
        await Expect(owner.PostAsJsonAsync(primary, first), HttpStatusCode.Conflict, "NotArrived");
        clock.Arrive();
        await Expect(owner.PostAsJsonAsync(primary, beforeWalk), HttpStatusCode.Conflict, "StaleMovement");
        await Expect(owner.PostAsJsonAsync(primary, first with { ExpectedRunRevision = first.ExpectedRunRevision + 1 }),
            HttpStatusCode.Conflict, "StaleRun");
        await Expect(owner.PostAsJsonAsync(primary, first with { ExpectedGeometryRevision = first.ExpectedGeometryRevision + 1 }),
            HttpStatusCode.Conflict, "StaleGeometry");
        await Expect(stranger.PostAsJsonAsync(primary, first), HttpStatusCode.NotFound);

        var simultaneous = await Task.WhenAll(Ok(owner.PostAsJsonAsync(primary, first)), Ok(owner.PostAsJsonAsync(primary, first)));
        simultaneous.Select(payload => payload.GetProperty("status").GetString()).Should().BeEquivalentTo(new[] { "Applied", "Replayed" });
        var firstView = simultaneous[0].GetProperty("view");
        firstView.GetProperty("runRevision").GetInt64().Should().Be(run.Revision + 1);
        firstView.GetProperty("caches").EnumerateArray().Count(entry => entry.GetProperty("state").GetString() == "Collected").Should().Be(1);

        await Expect(owner.PostAsJsonAsync(primary, first with { ExpectedMovementRevision = first.ExpectedMovementRevision + 1 }),
            HttpStatusCode.Conflict, "DuplicatePayload");
        await Expect(owner.PostAsJsonAsync(secondary, first), HttpStatusCode.Conflict, "DuplicatePayload");
        await Expect(owner.PostAsJsonAsync(primary, first with { RequestId = Guid.NewGuid() }), HttpStatusCode.Conflict, "Collected");
        var afterFirst = (await Ok(owner.GetAsync(root + "/session"))).Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;
        afterFirst.Revision.Should().Be(first.ExpectedMovementRevision);

        var secondWalk = await Walk(afterFirst, Cell(entries[1]));
        clock.Arrive();
        var second = new SpatialHallCacheOrder(Guid.NewGuid(), run.Revision + 1, secondWalk.Revision, secondWalk.GeometryRevision);
        (await Ok(owner.PostAsJsonAsync(secondary, second))).GetProperty("status").GetString().Should().Be("Applied");
        (await Ok(owner.PostAsJsonAsync(primary, first))).GetProperty("status").GetString().Should().Be("Replayed");

        var reloaded = await Ok(owner.GetAsync(path));
        var persisted = reloaded.GetProperty("caches").EnumerateArray().ToArray();
        persisted.Select(Id).Should().Equal(entries.Select(Id));
        persisted.Select(Cell).Should().Equal(entries.Select(Cell));
        persisted.Count(entry => entry.GetProperty("state").GetString() == "Collected").Should().Be(2);

        using var scope = host.Services.CreateScope();
        var aggregate = await scope.ServiceProvider.GetRequiredService<IRunRepository>().GetByIdAsync(new RunId(run.Id), default);
        aggregate.Should().NotBeNull();
        aggregate!.CurrentRoom.CurrentNodeId.Should().BeNull();
        aggregate.CurrentRoom.Nodes.Select(node => node.Id.Value).Should().BeEquivalentTo(run.CurrentRoom.Nodes.Select(node => node.Id));
        aggregate.GetSpatialHallCacheReceipts().Select(receipt => receipt.AnchorId).Should().BeEquivalentTo(new[] { Id(entries[0]), Id(entries[1]) });
        var db = scope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
        var events = await db.OutboxMessages.ToListAsync();
        events.Should().HaveCount(2).And.OnlyContain(message => message.Type == nameof(HallTreasurePalaceShardsIntegrationEvent));
        events.Select(message => message.Id).Should().OnlyHaveUniqueItems();
        foreach (var message in events)
            JsonSerializer.Deserialize<HallTreasurePalaceShardsIntegrationEvent>(message.PayloadJson).Should()
                .Be(new HallTreasurePalaceShardsIntegrationEvent(message.Id, run.Id, run.PlayerId, 15));

        async Task<SpatialPreviewView> Walk(SpatialPreviewView from, SpatialCell cell) =>
            (await Ok(owner.PostAsJsonAsync(root + "/commands",
                new SpatialPreviewOrder(Guid.NewGuid(), from.RoomInstanceId, from.Revision, from.GeometryRevision, cell, null))))
            .Deserialize<SpatialPreviewView>(JsonSerializerOptions.Web)!;
    }

    private static string Id(JsonElement entry) => entry.GetProperty("anchorId").GetString()!;
    private static SpatialCell Cell(JsonElement entry) => entry.GetProperty("cell").Deserialize<SpatialCell>(JsonSerializerOptions.Web);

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

    private sealed class CacheClock : TimeProvider
    {
        private DateTimeOffset _time = DateTimeOffset.Parse("2026-12-19T19:00:00Z");
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
