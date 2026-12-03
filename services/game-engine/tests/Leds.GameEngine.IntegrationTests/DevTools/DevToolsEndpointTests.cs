using FluentAssertions;
using Leds.GameEngine.Api.DevTools;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;

namespace Leds.GameEngine.IntegrationTests.DevTools;

[Collection("GameEngineApi")]
public sealed class DevToolsEndpointTests
{
    private const string Token = "local-devtools-token";
    private readonly GameEngineApiFactory _factory;

    public DevToolsEndpointTests(GameEngineApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Status_ShouldReturnNotFound_WhenEnvironmentIsProduction()
    {
        using var client = CreateClient(environment: "Production", enabled: true, includeToken: true);

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Status_ShouldReturnNotFound_WhenDevToolsDisabled()
    {
        using var client = CreateClient(environment: "Development", enabled: false, includeToken: true);

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Status_ShouldReturnForbidden_WhenTokenMissing()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false);

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Status_ShouldReturnUnauthorized_WhenAccountIsNotAuthenticated()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: true,
            role: null);

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Status_ShouldReturnForbidden_WhenAccountIsPlayer()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: true,
            role: "Player");

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Status_ShouldReturnForbidden_WhenTokenInvalid()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, token: "wrong-token");

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Status_ShouldReturnOk_WhenDevelopmentEnabledAndTokenValid()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);

        var response = await client.GetAsync("/api/dev/v2/status");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var payload = await response.Content.ReadFromJsonAsync<DevToolsStatusPayload>();
        payload.Should().NotBeNull();
        payload!.Enabled.Should().BeTrue();
        payload.Environment.Should().Be("Development");
    }

    [Fact]
    public async Task ResetSandbox_ShouldCreateDeveloperIslandRunWithoutDevToolsToken()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: false,
            role: "Developer");

        var response = await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();
        payload!.Run.Mode.Should().Be("DeveloperSandbox");
    }

    [Fact]
    public async Task ResetSandbox_ShouldReplacePreviousSandbox()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: false,
            role: "Developer");
        var request = new { CharacterId = GameEngineApiFactory.TestPlayerId };

        var firstResponse = await client.PostAsJsonAsync("/api/dev/v2/sandboxes/reset", request);
        var first = await firstResponse.Content.ReadFromJsonAsync<StartRunResponse>();
        var secondResponse = await client.PostAsJsonAsync("/api/dev/v2/sandboxes/reset", request);
        var secondBody = await secondResponse.Content.ReadAsStringAsync();

        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK, because: secondBody);
        var second = await secondResponse.Content.ReadFromJsonAsync<StartRunResponse>();
        second!.Run.Id.Should().NotBe(first!.Run.Id);
        second.Run.Seed.Should().Be(first.Run.Seed,
            because: "resetting the island must recreate the same deterministic test environment");
    }

    [Fact]
    public async Task CurrentSandbox_ShouldReturnExistingSandboxWithoutResettingIt()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: false,
            role: "Developer");
        var createdResponse = await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });
        var created = await createdResponse.Content.ReadFromJsonAsync<StartRunResponse>();

        var response = await client.GetAsync(
            $"/api/dev/v2/sandboxes/current?characterId={GameEngineApiFactory.TestPlayerId}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<DeveloperSandboxResponse>();
        payload!.Run.Should().NotBeNull();
        payload.Run!.Id.Should().Be(created!.Run.Id);
        payload.Run.Mode.Should().Be("DeveloperSandbox");
    }

    [Fact]
    public async Task CurrentSandbox_ShouldNotReturnSandboxCreatedForAnotherCharacter()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: false,
            role: "Developer");
        await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });

        var response = await client.GetAsync(
            $"/api/dev/v2/sandboxes/current?characterId={Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<DeveloperSandboxResponse>();
        payload!.Run.Should().BeNull();
    }

    [Fact]
    public async Task ResetSandbox_ShouldReturnNotFound_WhenEnvironmentIsProduction()
    {
        using var client = CreateClient(
            environment: "Production",
            enabled: true,
            includeToken: false,
            role: "Administrator");

        var response = await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ResetSandbox_ShouldRejectPlayerRole()
    {
        using var client = CreateClient(
            environment: "Development",
            enabled: true,
            includeToken: false,
            role: "Player");

        var response = await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RunMutation_ShouldReturnForbidden_WhenRunIsNotADeveloperSandbox()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartRunAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ForcePalaceRoomState_ShouldUpdateOnlyCurrentRoom()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);
        var initialRoomId = run.Run.CurrentRoom.Id;

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/palace-state",
            new { State = "Silent" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();

        payload.Should().NotBeNull();
        payload!.Run.CurrentRoom.Id.Should().Be(initialRoomId);
        payload.Run.CurrentRoom.PalaceState!.Key.Should().Be("silent");
        payload.Run.Rooms.Single(room => room.Id == initialRoomId).PalaceState!.Key.Should().Be("silent");
    }

    [Fact]
    public async Task ForceRoomClimate_ShouldExposeCurrentRoomClimate()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();

        payload.Should().NotBeNull();
        payload!.Run.CurrentRoom.ActiveClimate.Should().Be("Heatwave");
        payload.Run.ActiveModifiers.Should().ContainSingle(modifier =>
            modifier.Type == "RoomClimate" &&
            modifier.SourceType == "DevTools" &&
            modifier.Value == 3);
    }

    [Fact]
    public async Task ActivateLaw_ShouldBeIdempotent_AndClearLawsShouldRemoveActiveLaws()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);

        var firstResponse = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/laws/activate",
            new { LawKey = "law-silence-v1" });
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var secondResponse = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/laws/activate",
            new { LawKey = "law-silence-v1" });
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var secondPayload = await secondResponse.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        secondPayload.Should().NotBeNull();
        secondPayload!.Run.ActivePalaceLaws.Count(law => law.Key == "law-silence-v1").Should().Be(1);

        var clearResponse = await client.PostAsync($"/api/dev/v2/runs/{run.Run.Id}/laws/clear", null);
        clearResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var clearPayload = await clearResponse.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        clearPayload.Should().NotBeNull();
        clearPayload!.Run.ActivePalaceLaws.Should().BeEmpty();
    }

    [Fact]
    public async Task AdvanceRooms_ShouldUseNormalRoomGenerationPipeline()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/advance-rooms",
            new { Count = 2 });
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();

        payload.Should().NotBeNull();
        payload!.Run.CurrentDepth.Should().Be(2);
        payload.Run.Rooms.Should().ContainSingle()
            .Which.Id.Should().Be(payload.Run.CurrentRoom.Id,
                because: "the runtime DTO intentionally exposes only the current spatial room");
        payload.Run.MarkovMatrixVersion.Should().Be(run.Run.MarkovMatrixVersion);
    }

    [Theory]
    [InlineData("Calme", 1)]
    [InlineData("Tendu", 2)]
    [InlineData("Dangereux", 3)]
    [InlineData("Perilleux", 4)]
    [InlineData("Fatal", 5)]
    public async Task StartCombatScenario_ShouldLaunchARealTacticalCombatAtRequestedRisk(
        string riskTier,
        int expectedRiskLevel)
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/combat-scenarios/start",
            new { RiskTier = riskTier });
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsCombatScenarioResult>();

        payload.Should().NotBeNull();
        payload!.Run.ActiveCombatId.Should().NotBeNull();
        payload.EncounterDraft.RiskLevel.Should().Be(expectedRiskLevel);
        payload.Combat.Id.Should().Be(payload.Run.ActiveCombatId!.Value.ToString());
        payload.Combat.Enemies.Should().NotBeEmpty();
    }

    [Fact]
    public async Task StartCombatScenario_ShouldRejectASecondCombatWhileOneIsActive()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);
        var endpoint = $"/api/dev/v2/runs/{run.Run.Id}/combat-scenarios/start";

        var first = await client.PostAsJsonAsync(endpoint, new { RiskTier = "Tendu" });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.PostAsJsonAsync(endpoint, new { RiskTier = "Fatal" });

        second.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UnlockSkill_ShouldAddSkillToSandboxSnapshotOnly()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);

        var response = await client.PostAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/characters/{GameEngineApiFactory.TestPlayerId}/skills/skill.basic.guard/unlock",
            null);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        var protagonist = payload!.Run.Party!.Members.Single(member => member.IsActive);
        protagonist.Skills.Should().ContainSingle(skill =>
            skill.Key == "skill.basic.guard" && skill.TemporarySlot == "DeveloperSandbox");
    }

    [Fact]
    public async Task MapPlaytest_PreservesExistingWorkAndResolvesTheAuthoredExit()
    {
        using var client = CreateClient("Development", enabled: true, includeToken: false);
        var normal = await StartRunAsync(client);
        var sandbox = await StartSandboxAsync(client);

        const string endpoint = "/api/dev/v2/sandboxes/map-playtest";
        var firstResponse = await client.PostAsJsonAsync(endpoint, CreateMapRequest());
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK, await firstResponse.Content.ReadAsStringAsync());
        var first = (await firstResponse.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        first.Mode.Should().Be("DeveloperMapPlaytest");
        first.CurrentRoom.CatalogName.Should().Be("Une carte d’essai");

        var invalid = await client.PostAsJsonAsync(endpoint, CreateMapRequest(valid: false));
        invalid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var saved = await client.GetFromJsonAsync<StartRunResponse>($"/api/v2/runs/{first.Id}");
        saved!.Run.Status.Should().Be("Active");

        var secondResponse = await client.PostAsJsonAsync(endpoint, CreateMapRequest());
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK, await secondResponse.Content.ReadAsStringAsync());
        var second = (await secondResponse.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        second.Id.Should().NotBe(first.Id);
        var replaced = await client.GetFromJsonAsync<StartRunResponse>($"/api/v2/runs/{first.Id}");
        replaced!.Run.Outcome.Should().Be("Abandon");
        var normalRead = await client.GetFromJsonAsync<StartRunResponse>($"/api/v2/runs/{normal.Run.Id}");
        normalRead!.Run.Status.Should().Be("Active");
        var sandboxRead = await client.GetFromJsonAsync<StartRunResponse>($"/api/v2/runs/{sandbox.Run.Id}");
        sandboxRead!.Run.Status.Should().Be("Active");

        var root = $"/api/v2/runs/{second.Id}";
        var exitNode = second.CurrentRoom.Nodes.Single(node => node.Type == "Exit");
        using var premature = await client.PostAsync($"{root}/nodes/{exitNode.Id}/exit", null);
        premature.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using var moved = await client.PostAsJsonAsync($"{root}/party/move", new { TargetX = 3, TargetY = 0 });
        moved.StatusCode.Should().Be(HttpStatusCode.OK, await moved.Content.ReadAsStringAsync());
        using var finished = await client.PostAsync($"{root}/nodes/{exitNode.Id}/exit", null);
        finished.StatusCode.Should().Be(HttpStatusCode.OK, await finished.Content.ReadAsStringAsync());
        var result = (await finished.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        result.Status.Should().Be("Resolved");
        result.Outcome.Should().Be("Success");
        result.CurrentRoom.Id.Should().Be(second.CurrentRoom.Id);

        client.DefaultRequestHeaders.Remove("X-Test-Role");
        using var hiddenWithoutRole = await client.GetAsync(root);
        hiddenWithoutRole.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task MapPlaytest_UsesTheExistingDeveloperRoutePolicy()
    {
        using var player = CreateClient("Development", enabled: true, includeToken: false, role: "Player");
        using var denied = await player.PostAsJsonAsync("/api/dev/v2/sandboxes/map-playtest", CreateMapRequest());
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var production = CreateClient("Production", enabled: true, includeToken: false);
        using var hidden = await production.PostAsJsonAsync("/api/dev/v2/sandboxes/map-playtest", CreateMapRequest());
        hidden.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static object CreateMapRequest(bool valid = true) => new
    {
        CharacterId = GameEngineApiFactory.TestPlayerId,
        Draft = new MapPlaytestDraft("Une carte d’essai", "Forest", 4, 4,
            new(0, 0), new(3, 0), valid
                ? [new(0, 0, 0, false, false), new(1, 0, 1, false, true, "moss", "urn"),
                   new(2, 0, 0, false, false), new(3, 0, 0, false, false)]
                : [new(0, 0, 0, false, false), new(3, 0, 0, false, false)])
    };

    private HttpClient CreateClient(
        string environment,
        bool enabled,
        bool includeToken,
        string? token = null,
        string? role = "Developer")
    {
        _factory.ResetDatabase();

        var client = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting(
                "Authentication:Jwt:SigningKey",
                GameEngineApiFactory.TestJwtSigningKey);
            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DevTools:Enabled"] = enabled.ToString(),
                    ["DevTools:Token"] = Token
                });
            });
        }).CreateClient();

        if (includeToken)
            client.DefaultRequestHeaders.Add("X-Leds-DevTools-Token", token ?? Token);
        if (role is not null)
            client.DefaultRequestHeaders.Add("X-Test-Role", role);

        return client;
    }

    private static async Task<StartRunResponse> StartRunAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v2/runs",
            new { PlayerId = Guid.Parse("11111111-1111-1111-1111-111111111111") });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();
        payload.Should().NotBeNull();
        return payload!;
    }

    private static async Task<StartRunResponse> StartSandboxAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/dev/v2/sandboxes/reset",
            new { CharacterId = GameEngineApiFactory.TestPlayerId });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();
        payload.Should().NotBeNull();
        return payload!;
    }

    private sealed record DevToolsStatusPayload(bool Enabled, string Environment);
}
