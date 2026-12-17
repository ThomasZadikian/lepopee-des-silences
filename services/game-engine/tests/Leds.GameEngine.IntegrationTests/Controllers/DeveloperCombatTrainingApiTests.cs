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
    public async Task HallWorkshopCopiesTheLivePartyAndLeavesTheOriginalRunUntouched()
    {
        factory.ResetDatabase();
        using var developer = Client(factory, "Developer");
        using var player = Client(factory, "Player");
        using var stranger = Client(factory, "Developer", Guid.NewGuid());
        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
        var now = DateTimeOffset.UtcNow;
        var node = MapNode.Create(NodeEventType.Combat, 1, "test", 0, 0, []);
        var room = Room.Create(0, RoomType.Threshold, "Neutral", bossProfile: null, nodes: [node]);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall du Palais", null, null, null, null, null, false));
        var source = Run.StartNew(GameEngineApiFactory.TestPlayerId, "hall-copy-test", Room.InfiniteWayLayout,
            "test", room, now, maxHp: 120, currentHp: 75, attack: 34, defense: 19, speed: 80,
            mana: 30, maxMana: 60, focus: 6, magicAttack: 17, magicDefense: 22,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

        var weapon = RunItem.Create("canon.item.lanterne", "Arme d’intégration", "", RunItemType.Weapon,
            RunItemRarity.Legendary, 1, RunItemEffectType.None, 0);
        source.AddRunItem(weapon);
        var hero = RunCharacterSnapshot.Create(GameEngineApiFactory.TestPlayerId, "character.player.self",
            "Aster", RunCharacterStatSnapshot.Create(120, 34, 19, 3, 80, 0, 6, 60, 0, 17, 22), [],
            [weapon.DefinitionKey], "Neutral", [new(weapon.Id.Value, Guid.NewGuid(), weapon.DefinitionKey, "Weapon")]);
        var tree = HeroTalentTrees.For(hero.DefinitionKey)!;
        var talents = tree.Branches[0].Talents.Select(n => n.Key).Append(tree.Capstone!.Key)
            .Append("porteur.heroic.1").ToArray();
        hero.ReplaceTalentKeys(talents);
        var companions = new[] { ("character.mina", "Mina"), ("character.thomas", "Thomas"), ("character.mane", "Mané") }
            .Select(pair => RunCharacterSnapshot.Create(Guid.NewGuid(), pair.Item1, pair.Item2,
                RunCharacterStatSnapshot.Create(80, 11, 6, 0, 30, 0, 4, 50, 0, 22, 10), [], emotionalRegisterCode: "Neutral"))
            .ToArray();
        companions[0].UpdateCurrentResources(23, 16);
        companions[0].ReplaceTalentKeys(["mina.the-world.1"]);
        companions[2].UpdateCurrentResources(0, 11);
        source.AttachPlayerSnapshot(RunPlayerSnapshot.Create(source.PlayerId, "Équipe", [hero, .. companions], now));
        await repository.AddAsync(source, default);

        var sourcePath = $"/api/v2/runs/{source.Id.Value:D}";
        var createPath = $"/api/dev/v2/sandboxes/from-hall/{source.Id.Value:D}";
        var setup = new { enemies = new[] { new { kind = "dummy", level = 1, rarity = "Common" } } };
        Assert.Equal(HttpStatusCode.Forbidden, (await player.PostAsJsonAsync(createPath, setup)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PostAsJsonAsync(createPath, setup)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await developer.PostAsJsonAsync(createPath,
            new { setup.enemies, reinforcedParty = true })).StatusCode);
        var before = (await Json(developer, sourcePath)).GetProperty("run").GetRawText();

        using var opened = await developer.PostAsJsonAsync(createPath, setup);
        Assert.True(opened.IsSuccessStatusCode, await opened.Content.ReadAsStringAsync());
        var sandbox = (await opened.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("run");
        var sandboxId = sandbox.GetProperty("id").GetGuid();
        Assert.NotEqual(source.Id.Value, sandboxId);
        Assert.Equal(source.Id.Value, sandbox.GetProperty("developerSourceRunId").GetGuid());
        Assert.Equal("DeveloperCombatTraining", sandbox.GetProperty("mode").GetString());
        var copied = await repository.GetByIdAsync(new RunId(sandboxId), default);
        Assert.NotNull(copied);
        var copiedHero = copied.PlayerSnapshot!.Characters.First();
        var copiedGear = Assert.Single(copied.OwnedRunItems);
        Assert.Equal(talents, copiedHero.TalentKeys);
        Assert.NotEqual(hero.Id, copiedHero.Id);
        Assert.NotEqual(weapon.Id, copiedGear.Id);
        Assert.Null(Assert.Single(copiedHero.EquipmentLoadout).SourceOwnedItemInstanceId);

        var combat = copied.RequireActiveTacticalCombat();
        Assert.Equal(new[] { "Aster", "Mané", "Mina", "Thomas" },
            combat.Allies.Select(ally => ally.DisplayName).Order(StringComparer.Ordinal));
        var porteur = combat.Allies.Single(ally => ally.DisplayName == "Aster");
        Assert.Equal(204, porteur.MaxVitality);
        Assert.Equal(128, porteur.CurrentVitality);
        Assert.Equal(56, porteur.Mana); // 30 × 1.7, puis +5 au début de son premier tour.
        Assert.Equal(58, porteur.EffectiveAttackPower);
        Assert.Equal(25, combat.Allies.Single(ally => ally.DisplayName == "Mina").CurrentVitality);
        Assert.True(combat.Allies.Single(ally => ally.DisplayName == "Mané").IsDefeated);

        developer.DefaultRequestHeaders.Add("X-Leds-DevTools-Token", GameEngineApiFactory.DevToolsToken);
        using var completed = await developer.PostAsJsonAsync($"/api/dev/v2/runs/{sandboxId:D}/combats/current/kill-enemies", new { });
        Assert.True(completed.IsSuccessStatusCode, await completed.Content.ReadAsStringAsync());
        Assert.Equal(before, (await Json(developer, sourcePath)).GetProperty("run").GetRawText());
        Assert.Equal(HttpStatusCode.Conflict, (await developer.PostAsJsonAsync(
            $"/api/dev/v2/sandboxes/from-hall/{sandboxId:D}", setup)).StatusCode);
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
