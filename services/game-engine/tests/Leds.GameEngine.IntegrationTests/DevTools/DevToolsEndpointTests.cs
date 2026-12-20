using FluentAssertions;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Api.DevTools;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.GetOpenRunForPlayer;
using Leds.GameEngine.Application.Runs.StartRun;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;

using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.HallTreasure;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.DevTools;

[Collection("GameEngineApi")]
public sealed class DevToolsEndpointTests
{
    private static readonly string Token = $"fixture-{Guid.NewGuid():N}";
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
        payload!.Run.Mode.Should().Be("DeveloperCombatTraining");
        payload.Run.ActiveCombatId.Should().NotBeNull();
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
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false, hallFixture: true);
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
        payload.Run.Mode.Should().Be("DeveloperCombatTraining");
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
    public async Task RunMutation_CannotAlterOwnedSpatialRun(string role)
    {
        using var client = CreateClient("Development", true, true, role: role, hallFixture: true);
        var run = await StartRunAsync(client);
        using var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate", new { Climate = "Heatwave" });
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("spatial_action_required");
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
        var id = Guid.NewGuid();
        client.DefaultRequestHeaders.Remove("X-Test-Role");
        client.DefaultRequestHeaders.Add("X-Test-Role", requestRole);

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(expectedStatus);
    }

    [Fact]
    public async Task RunMutation_ShouldForbidAnotherOwnersRunEvenForAdministrator()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, role: "Administrator");
        var run = await StartSandboxAsync(client);
        client.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        var mutation = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        mutation.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RunMutation_ShouldConflict_WhenOwnedRunWasSuspended()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, combatTraining: false);
        var run = await StartSandboxAsync(client);
        var suspension = await client.PostAsync($"/api/v2/runs/{run.Run.Id}/save-and-exit", null);
        suspension.EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task RemovedPalaceSystemsHaveNoDevToolsRoutes()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var id = Guid.NewGuid();
        var psyche = await client.GetAsync($"/api/dev/v2/runs/{id}/psyche");
        var roomState = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{id}/current-room/palace-state", new { State = "Silent" });
        psyche.StatusCode.Should().Be(HttpStatusCode.NotFound);
        roomState.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ForceRoomClimate_ShouldExposeCurrentRoomClimate()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, combatTraining: false);
        var run = await StartSandboxAsync(client);
        run.Run.CurrentRoom.Nodes.Should().BeEmpty();

        var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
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

    [Theory]
    [InlineData("advance-rooms")]
    [InlineData("combat-scenarios/start")]
    public async Task Debug_actions_cannot_bypass_spatial_progression(string command)
    {
        using var client = CreateClient("Development", true, true, hallFixture: true);
        var run = (await StartRunAsync(client)).Run;
        using var response = await client.PostAsJsonAsync($"/api/dev/v2/runs/{run.Id}/{command}", new { Count = 2 });
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("spatial_action_required");
        var saved = (await client.GetFromJsonAsync<GetRunByIdResponse>($"/api/v2/runs/{run.Id}"))!.Run;
        saved.Revision.Should().Be(run.Revision);
        saved.CurrentRoom.Id.Should().Be(run.CurrentRoom.Id);
        saved.ActiveCombatId.Should().BeNull();
    }

    [Fact]
    public async Task StandaloneSpellEndpointsAreRetiredEvenForAuthorizedDevelopmentSessions()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartSandboxAsync(client);
        var endpoint = $"/api/dev/v2/runs/{run.Run.Id}/characters/{GameEngineApiFactory.TestPlayerId}/skills/skill.basic.guard";

        using var grant = await client.PostAsync($"{endpoint}/unlock", null);
        using var toggle = await client.PutAsJsonAsync($"{endpoint}/equipped", new { Equipped = true });
        grant.StatusCode.Should().Be(HttpStatusCode.NotFound);
        toggle.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private HttpClient CreateClient(
        string environment,
        bool enabled,
        bool includeToken,
        string? token = null,
        string? role = "Developer",
        bool hallFixture = false, bool combatTraining = true)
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
                    ["CatalogContent:DeveloperTrainingEnabled"] = combatTraining.ToString(),
                    ["DevTools:Token"] = Token
                });
            });
            if (hallFixture)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<ICatalogContentGateway>();
                    services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
                    {
                        RoomDefinitions = [..new StubCatalogContentGateway().RoomDefinitions, new CatalogRoomDefinition(Room.HallCatalogKey, "Hall", "", null,
                            "Palais intérieur", "Common", "Welcome", 0, int.MaxValue, 1, null, null, null,
                            null, null, false, "palais", true, false, [])],
                        WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", Room.HallCatalogKey), new CatalogWorldDefinition("developer-island", "Île", "room.developer-island.hub")],

                    });
                });
            }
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

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        var payload = await response.Content.ReadFromJsonAsync<StartRunResponse>();
        payload.Should().NotBeNull();
        return payload!;
    }

    private sealed record DevToolsStatusPayload(bool Enabled, string Environment);
}
