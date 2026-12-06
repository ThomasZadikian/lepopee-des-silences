using FluentAssertions;
using Leds.GameEngine.Api.DevTools;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.GetOpenRunForPlayer;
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
    public async Task ResetSandbox_ShouldNotReplaceNormalRun()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false);
        var sandbox = await StartSandboxAsync(client);
        var normalRun = await StartRunAsync(client);
        var reset = await StartSandboxAsync(client);

        var openResponse = await client.GetAsync($"/api/v2/runs/open?playerId={GameEngineApiFactory.TestPlayerId}");
        openResponse.EnsureSuccessStatusCode();
        var openRun = await openResponse.Content.ReadFromJsonAsync<GetOpenRunForPlayerResponse>();

        reset.Run.Id.Should().NotBe(sandbox.Run.Id);
        openRun!.Run!.Id.Should().Be(normalRun.Run.Id);
        openRun.Run.Status.Should().Be("Active");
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

    [Theory]
    [InlineData("Developer")]
    [InlineData("Administrator")]
    public async Task RunMutation_ShouldAffectOwnedNormalRun(string role)
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, role: role);
        var run = await StartRunAsync(client);
        run.Run.Mode.Should().Be("Normal");

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        payload!.Run.Id.Should().Be(run.Run.Id);
        payload.Run.Mode.Should().Be("Normal");
        payload.Run.CurrentRoom.ActiveClimate.Should().Be("Heatwave");
    }

    [Theory]
    [InlineData("Production", true, "Administrator", true, HttpStatusCode.NotFound)]
    [InlineData("Development", false, "Developer", true, HttpStatusCode.NotFound)]
    [InlineData("Development", true, "Developer", false, HttpStatusCode.Forbidden)]
    [InlineData("Development", true, "Player", true, HttpStatusCode.Forbidden)]
    public async Task RunMutation_ShouldStillRequireAllDevToolsGuards(
        string environment, bool enabled, string requestRole, bool useToken, HttpStatusCode expectedStatus)
    {
        using var client = CreateClient(environment, enabled, includeToken: useToken);
        var run = await StartRunAsync(client);
        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", requestRole);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(expectedStatus);
    }

    [Fact]
    public async Task RunAccess_ShouldForbidAnotherOwnersRunEvenForAdministrator()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, role: "Administrator");
        var run = await StartRunAsync(client);
        client.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        var mutation = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });
        var inspection = await client.GetAsync($"/api/dev/v2/runs/{run.Run.Id}/psyche");

        mutation.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        inspection.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RunMutation_ShouldConflict_WhenOwnedRunWasSuspended()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartRunAsync(client);
        var suspension = await client.PostAsync($"/api/v2/runs/{run.Run.Id}/save-and-exit", null);
        suspension.EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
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

    [Theory]
    [InlineData(true, "DeveloperSandbox")]
    [InlineData(false, "DevTools")]
    public async Task TestSkills_ShouldPersistPerCharacterAndEnterCombatOnlyWhenEquipped(bool sandbox, string equippedSlot)
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = sandbox ? await StartSandboxAsync(client) : await StartRunAsync(client);
        var runId = run.Run.Id;
        const string skillKey = "skill.basic.shield";
        var heroId = GameEngineApiFactory.TestPlayerId;
        var path = $"/api/dev/v2/runs/{runId}";
        string Skill(Guid id) => $"{path}/characters/{id}/skills/{skillKey}";

        using var allyResponse = await client.PostAsJsonAsync($"{path}/party/add-ally",
            new { CompanionNpcKey = "npc.test.offering-giver" });
        allyResponse.EnsureSuccessStatusCode();
        var allyResult = await allyResponse.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        var companion = allyResult!.Run.Party!.Members.Single(member => !member.IsActive);

        using var grant = await client.PostAsync($"{Skill(companion.Id)}/unlock", null);
        grant.EnsureSuccessStatusCode();
        var grantResult = await grant.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        grantResult!.Run.Party!.Members.Single(member => member.Id == companion.Id).Skills
            .Should().ContainSingle(skill => skill.Key == skillKey && skill.TemporarySlot == "DevToolsReserve");
        grantResult.Run.Party.Members.Single(member => member.Id == heroId).Skills
            .Should().NotContain(skill => skill.Key == skillKey);

        using var heroGrant = await client.PostAsync($"{Skill(heroId)}/unlock", null);
        heroGrant.EnsureSuccessStatusCode();
        using var heroEquip = await client.PutAsJsonAsync($"{Skill(heroId)}/equipped", new { Equipped = true });
        heroEquip.EnsureSuccessStatusCode();
        using var heroUnequip = await client.PutAsJsonAsync($"{Skill(heroId)}/equipped", new { Equipped = false });
        heroUnequip.EnsureSuccessStatusCode();
        using var companionEquip = await client.PutAsJsonAsync($"{Skill(companion.Id)}/equipped", new { Equipped = true });
        companionEquip.EnsureSuccessStatusCode();

        using var repeatedGrant = await client.PostAsync($"{Skill(companion.Id)}/unlock", null);
        repeatedGrant.EnsureSuccessStatusCode();
        var repeated = await repeatedGrant.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        repeated!.Run.Party!.Members.Single(member => member.Id == companion.Id).Skills
            .Should().ContainSingle(skill => skill.Key == skillKey && skill.TemporarySlot == equippedSlot);

        using var sync = await client.PostAsync($"/api/v2/runs/{runId}/sync-skills", null);
        sync.EnsureSuccessStatusCode();
        using var battle = await client.PostAsJsonAsync($"{path}/combat-scenarios/start", new { RiskTier = "Calme" });
        battle.StatusCode.Should().Be(HttpStatusCode.OK, because: await battle.Content.ReadAsStringAsync());
        var result = await battle.Content.ReadFromJsonAsync<DevToolsCombatScenarioResult>();
        result!.Run.Party!.Members.Single(member => member.Id == heroId).Skills
            .Should().ContainSingle(skill => skill.Key == skillKey && skill.TemporarySlot == "DevToolsReserve");
        result.Combat.Allies.Single(ally => ally.Combatant.DisplayName == companion.DisplayName).Combatant.Skills
            .Should().ContainSingle(skill => skill.Key == skillKey);
        result.Combat.Allies.Single(ally => ally.Combatant.DisplayName != companion.DisplayName).Combatant.Skills
            .Should().NotContain(skill => skill.Key == skillKey);

        using var changeDuringCombat = await client.PutAsJsonAsync($"{Skill(companion.Id)}/equipped",
            new { Equipped = false });
        changeDuringCombat.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task TestSkills_ShouldNotReplaceOrToggleAnOrdinaryEquippedSkill()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartRunAsync(client);
        var endpoint = $"/api/dev/v2/runs/{run.Run.Id}/characters/{GameEngineApiFactory.TestPlayerId}/skills/skill.basic.guard";

        using var grant = await client.PostAsync($"{endpoint}/unlock", null);
        grant.EnsureSuccessStatusCode();
        var result = await grant.Content.ReadFromJsonAsync<DevToolsRunDebugResult>();
        result!.Run.Party!.Members.Single(member => member.IsActive).Skills
            .Should().ContainSingle(skill => skill.Key == "skill.basic.guard" && skill.TemporarySlot == "Permanent");

        using var toggle = await client.PutAsJsonAsync($"{endpoint}/equipped", new { Equipped = false });
        toggle.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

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
