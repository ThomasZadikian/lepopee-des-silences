using FluentAssertions;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SideBattleEndpointTests(GameEngineApiFactory factory)
    : RunIntegrationTestBase(factory.CreateClient())
{
    [Fact]
    public async Task ResolveEncounter_UsesRanksByDefault_AndPersistsAWholeTurnAcrossRequests()
    {
        var (run, node) = await StartRunWithCombatNodeAsync();
        await EnterNodeAsync(run.Id, node);
        var root = $"/api/v2/runs/{run.Id}/tactical-combat";
        using var entry = await Client.PostAsync($"/api/v2/runs/{run.Id}/current-event/resolve", null);
        var initial = (await ReadSuccess(entry)).GetProperty("tacticalCombat");
        initial.TryGetProperty("battlefield", out _).Should().BeFalse("combat no longer exposes a grid");
        initial.GetProperty("enemies").GetArrayLength().Should().BeInRange(1, 3);

        var actorId = initial.GetProperty("activeCombatantId").GetGuid();
        var actor = FindAlly(initial, actorId);
        actor.TryGetProperty("x", out _).Should().BeFalse();
        actor.TryGetProperty("y", out _).Should().BeFalse();
        actor.GetProperty("slot").GetInt32().Should().BeGreaterThanOrEqualTo(0);
        var from = actor.GetProperty("rank").GetString();
        from.Should().BeOneOf("front", "middle", "back");
        var to = from == "back" ? "front" : "back";

        using var stale = await Client.PostAsJsonAsync(root + "/rank", new { rank = to, actorId = Guid.NewGuid() });
        stale.IsSuccessStatusCode.Should().BeFalse("the player may only move the active actor");

        using var move = await Client.PostAsJsonAsync(root + "/rank", new { rank = to, actorId });
        var result = await ReadSuccess(move);
        var next = result.GetProperty("combat");
        FindAlly(next, actorId).GetProperty("rank").GetString().Should().Be(to);
        var firstEvent = result.GetProperty("events")[0];
        firstEvent.GetProperty("kind").GetString().Should().Be("Move");
        firstEvent.GetProperty("actorId").GetGuid().Should().Be(actorId);
        firstEvent.GetProperty("rank").GetString().Should().Be(to);
        firstEvent.GetProperty("previousRank").GetString().Should().Be(from);
        firstEvent.TryGetProperty("path", out _).Should().BeFalse();
        (next.GetProperty("activeCombatantId").GetGuid() != actorId
            || next.GetProperty("roundNumber").GetInt32() > initial.GetProperty("roundNumber").GetInt32())
            .Should().BeTrue("the move spends the whole activation, not just a movement budget");

        using var reload = await Client.GetAsync(root);
        var restored = await ReadSuccess(reload);
        FindAlly(restored, actorId).GetProperty("rank").GetString().Should().Be(to);
        restored.GetProperty("activeCombatantId").GetGuid().Should().Be(next.GetProperty("activeCombatantId").GetGuid());
        restored.GetProperty("roundNumber").GetInt32().Should().Be(next.GetProperty("roundNumber").GetInt32());
    }

    private static JsonElement FindAlly(JsonElement combat, Guid id) =>
        combat.GetProperty("allies").EnumerateArray()
            .Single(candidate => candidate.GetProperty("combatant").GetProperty("id").GetGuid() == id);

    private static async Task<JsonElement> ReadSuccess(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.Clone();
    }
}
