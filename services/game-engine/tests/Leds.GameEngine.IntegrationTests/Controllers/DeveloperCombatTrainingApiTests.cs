using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.IntegrationTests.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.Controllers;

[Collection("GameEngineApi")]
public sealed class DeveloperCombatTrainingApiTests(GameEngineApiFactory factory)
{
    private const string Reset = "/api/dev/v2/sandboxes/reset";
    private const string Availability = "/api/v2/traversal-availability";

    [Fact]
    public async Task DeveloperCanArmCounterGuardOnAnOwnedTrainingRunWithoutCatalogOrEquipment()
    {
        factory.ResetDatabase();
        using var app = BuildApp();
        using var developer = Client(app, "Developer");

        var availability = await Json(developer, Availability);
        Assert.False(availability.GetProperty("enabled").GetBoolean());
        Assert.True(availability.GetProperty("developerTrainingEnabled").GetBoolean());

        using var createdResponse = await developer.PostAsJsonAsync(Reset,
            new { characterId = GameEngineApiFactory.TestPlayerId, scenario = "melee" });
        Assert.True(createdResponse.IsSuccessStatusCode, await createdResponse.Content.ReadAsStringAsync());
        var created = await createdResponse.Content.ReadFromJsonAsync<JsonElement>();
        var run = created.GetProperty("run");
        var id = run.GetProperty("id").GetGuid();
        var runPath = $"/api/v2/runs/{id:D}";
        var combatPath = runPath + "/tactical-combat";
        Assert.Equal("DeveloperCombatTraining", run.GetProperty("mode").GetString());
        Assert.Equal(0, run.GetProperty("inventoryItems").GetArrayLength());
        Assert.NotEqual(Guid.Empty, run.GetProperty("activeCombatId").GetGuid());
        Assert.Equal("DeveloperCombatTraining", (await Json(developer, runPath))
            .GetProperty("run").GetProperty("mode").GetString());

        var runtime = await Json(developer, combatPath);
        Assert.True(runtime.GetProperty("counterGuard").GetProperty("available").GetBoolean());
        Assert.Empty(runtime.GetProperty("damageMeter").GetProperty("entries").EnumerateArray());
        var actorId = runtime.GetProperty("activeCombatantId").GetGuid();
        var action = await developer.PostAsJsonAsync(combatPath + "/counter-guard", new { actorId });
        Assert.Equal(HttpStatusCode.OK, action.StatusCode);
        var resolved = await action.Content.ReadFromJsonAsync<JsonElement>();
        var events = resolved.GetProperty("events");
        Assert.Equal("Contre-garde", events[0].GetProperty("skillName").GetString());
        Assert.Contains(events.EnumerateArray(), entry => entry.TryGetProperty("skillName", out var name)
            && name.GetString() == "Riposte");
        var measured = resolved.GetProperty("combat").GetProperty("damageMeter");
        Assert.False(measured.TryGetProperty("seconds", out _));
        Assert.False(measured.GetProperty("partial").GetBoolean());
        var riposte = Assert.Single(measured.GetProperty("entries").EnumerateArray(),
            entry => entry.GetProperty("skillName").GetString() == "Riposte");
        Assert.Equal(actorId, riposte.GetProperty("sourceId").GetGuid());
        var impact = events.EnumerateArray().Single(entry => entry.TryGetProperty("skillName", out var name) && name.GetString() == "Riposte")
            .GetProperty("impacts").EnumerateArray().Single(entry => entry.GetProperty("vitalityDelta").GetInt32() > 0);
        Assert.Equal(impact.GetProperty("vitalityDelta").GetInt64(),
            riposte.GetProperty("normal").GetInt64() + riposte.GetProperty("critical").GetInt64());
        Assert.Equal(measured.GetRawText(), (await Json(developer, combatPath)).GetProperty("damageMeter").GetRawText());
        Assert.Equal(measured.GetRawText(), (await Json(developer, combatPath)).GetProperty("damageMeter").GetRawText());
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await developer.PostAsJsonAsync("/api/v2/runs", new { playerId = GameEngineApiFactory.TestPlayerId })).StatusCode);

        using var outsider = Client(app, "Developer", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(combatPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync(runPath)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await outsider.PostAsJsonAsync(combatPath + "/counter-guard", new { actorId })).StatusCode);
        using var player = Client(app, "Player");
        Assert.Equal(HttpStatusCode.Forbidden, (await player.GetAsync(combatPath)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await player.PostAsJsonAsync(Reset, new { characterId = GameEngineApiFactory.TestPlayerId })).StatusCode);
        using var anonymous = Client(app);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(combatPath)).StatusCode);

        // A bad character selection cannot silently discard the active training.
        Assert.Equal(HttpStatusCode.NotFound,
            (await developer.PostAsJsonAsync(Reset, new { characterId = Guid.NewGuid() })).StatusCode);
        var current = await Json(developer, $"/api/dev/v2/sandboxes/current?characterId={GameEngineApiFactory.TestPlayerId:D}");
        Assert.Equal(id, current.GetProperty("run").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task ConfiguredFightValidatesEverySlotBeforeReplacingTheActiveFight()
    {
        factory.ResetDatabase();
        using var app = BuildApp();
        using var developer = Client(app, "Developer");
        var characterId = GameEngineApiFactory.TestPlayerId;
        using var response = await developer.PostAsJsonAsync(Reset, new
        {
            characterId,
            setup = new
            {
                heroTalent = "talent-rafale",
                enemies = new[]
                {
                    new { kind = "dummy", level = 4, rarity = "Rare", branch = (string?)"deni" },
                    new { kind = "boss", level = 7, rarity = "Epic", branch = (string?)null }
                }
            }
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var created = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("run").GetProperty("id").GetGuid();
        var tactical = await Json(developer, $"/api/v2/runs/{id:D}/tactical-combat");
        var enemies = tactical.GetProperty("enemies");
        Assert.Equal(2, enemies.GetArrayLength());
        Assert.Contains(enemies.EnumerateArray(), enemy => enemy.GetProperty("level").GetInt32() == 4
            && enemy.GetProperty("combatant").GetProperty("rarity").GetString() == "Rare");
        Assert.Contains(enemies.EnumerateArray(), enemy => enemy.GetProperty("level").GetInt32() == 7
            && enemy.GetProperty("combatant").GetProperty("rarity").GetString() == "Epic");

        using var invalid = await developer.PostAsJsonAsync(Reset, new
        {
            characterId,
            setup = new { enemies = new[] { new { kind = "boss", level = 8, rarity = "Epic" } } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        var current = await Json(developer, $"/api/dev/v2/sandboxes/current?characterId={characterId:D}");
        Assert.Equal(id, current.GetProperty("run").GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task TrainingOptOutKeepsBlankCatalogFullySuspended()
    {
        using var app = BuildApp(enabled: false);
        using var developer = Client(app, "Developer");
        var availability = await Json(developer, Availability);
        Assert.False(availability.GetProperty("enabled").GetBoolean());
        Assert.False(availability.GetProperty("developerTrainingEnabled").GetBoolean());
        Assert.Equal(HttpStatusCode.ServiceUnavailable,
            (await developer.PostAsJsonAsync(Reset, new { characterId = GameEngineApiFactory.TestPlayerId })).StatusCode);
    }

    private WebApplicationFactory<Program> BuildApp(bool enabled = true) => factory.WithWebHostBuilder(builder =>
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["CatalogContent:RunsEnabled"] = "false",
                ["CatalogContent:DeveloperTrainingEnabled"] = enabled ? "true" : "false"
            }));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ICatalogContentGateway>();
            services.AddSingleton(DispatchProxy.Create<ICatalogContentGateway, FailOnCatalogAccess>());
        });
    });

    private static HttpClient Client(WebApplicationFactory<Program> app, string? role = null, Guid? accountId = null)
    {
        var client = app.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        if (role is not null)
            client.DefaultRequestHeaders.Add("X-Test-Role", role);
        if (accountId is not null)
            client.DefaultRequestHeaders.Add("X-Test-Player-Id", accountId.Value.ToString("D"));
        return client;
    }

    private static async Task<JsonElement> Json(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public class FailOnCatalogAccess : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"Training called Catalog: {targetMethod?.Name}.");
    }
}
