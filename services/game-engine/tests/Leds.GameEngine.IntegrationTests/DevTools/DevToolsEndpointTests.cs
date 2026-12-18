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
using Leds.GameEngine.Application.Runs.ConfirmRoomExit;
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
    public async Task RunMutation_ShouldForbidAnotherOwnersRunEvenForAdministrator()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, role: "Administrator");
        var run = await StartRunAsync(client);
        client.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        var mutation = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/current-room/climate",
            new { Climate = "Heatwave" });

        mutation.StatusCode.Should().Be(HttpStatusCode.Forbidden);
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
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, hallFixture: true);
        var run = await StartRunAsync(client);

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

    [Fact]
    public async Task AdvanceRooms_ShouldUseNormalRoomGenerationPipeline()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true,
            hallFixture: true, laws: [], scriptedDuelParty: true);
        var started = await StartRunAsync(client);
        var afterDuel = await CrossFirstHallDuelAsync(client, started.Run.Id);

        using var response = await client.PostAsJsonAsync(
            $"/api/dev/v2/runs/{afterDuel.Id}/advance-rooms",
            new { Count = 2 });
        response.StatusCode.Should().Be(HttpStatusCode.OK, because: await response.Content.ReadAsStringAsync());
        var payload = (await response.Content.ReadFromJsonAsync<DevToolsRunDebugResult>())!;

        payload.Run.CurrentDepth.Should().Be(afterDuel.CurrentDepth + 2);
        payload.Run.CurrentRoomNumber.Should().Be(afterDuel.CurrentRoomNumber + 2);
        payload.Run.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);
        payload.Run.Rooms.Should().ContainSingle()
            .Which.Id.Should().Be(payload.Run.CurrentRoom.Id,
                because: "the runtime DTO intentionally exposes only the current spatial room");
        payload.Run.MarkovMatrixVersion.Should().Be(afterDuel.MarkovMatrixVersion);
        payload.Run.ActivePalaceLaws.Should().BeEmpty();
    }

    [Fact]
    public async Task HallRestRecoversOnceAndStillLeadsToTheThresholdDuel()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false, hallFixture: true);
        var started = await StartRunAsync(client);
        var path = $"/api/v2/runs/{started.Run.Id}";

        Guid restId;
        int expectedHp;
        int expectedMana;
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            var room = run.CurrentRoom;
            var rest = room.Nodes.Single(node => node.EventType == NodeEventType.Rest);
            restId = rest.Id.Value;
            var ancestors = new HashSet<NodeId>();
            void WalkBack(NodeId id)
            {
                if (!ancestors.Add(id)) return;
                foreach (var parent in room.GetNode(id).ParentNodeIds) WalkBack(parent);
            }
            WalkBack(rest.Id);
            // Reach the optional middle rest using only legal nodes from the real graph.
            while (!room.AvailableNodes.Any(node => node.Id == rest.Id))
            {
                run.SelectNode(room.AvailableNodes.First(node => ancestors.Contains(node.Id)).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            run.ApplyVitalityLoss(run.MaxHp / 2);
            run.PlayerState.SpendMana(run.PlayerState.Mana / 2);
            expectedHp = run.CurrentHp + (int)Math.Round(run.MaxHp * 0.25);
            expectedMana = Math.Min(run.PlayerState.MaxMana, run.PlayerState.Mana + (int)Math.Round(run.PlayerState.MaxMana * 0.25));
            await repository.UpdateAsync(run, CancellationToken.None);
        }

        using var enter = await client.PostAsync($"{path}/nodes/{restId}/enter", null);
        enter.StatusCode.Should().Be(HttpStatusCode.OK, because: await enter.Content.ReadAsStringAsync());
        using var resolution = await client.PostAsync($"{path}/current-event/resolve", null);
        resolution.StatusCode.Should().Be(HttpStatusCode.OK, because: await resolution.Content.ReadAsStringAsync());
        var outcome = (await resolution.Content.ReadFromJsonAsync<Leds.GameEngine.Application.Runs.ResolveCurrentEvent.ResolveCurrentEventResponse>())!;
        outcome.Outcome.ResolutionKind.Should().Be("RestResolved");
        outcome.Run.CurrentRoom.State.Should().Be("NodeResolved");
        outcome.Run.PendingRewardOfferId.Should().BeNull();
        using var duplicate = await client.PostAsync($"{path}/current-event/resolve", null);
        duplicate.IsSuccessStatusCode.Should().BeFalse();
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            run.CurrentHp.Should().Be(expectedHp);
            run.PlayerState.Mana.Should().Be(expectedMana);
        }
        using var progress = await client.PostAsync($"{path}/progress", null);
        progress.StatusCode.Should().Be(HttpStatusCode.OK, because: await progress.Content.ReadAsStringAsync());
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
            {
                run.SelectNode(run.CurrentRoom.AvailableNodes.First(n => n.EventType == NodeEventType.Combat).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            await repository.UpdateAsync(run, CancellationToken.None);
        }
        var reloaded = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        var exitNode = reloaded.CurrentRoom.AvailableNodes.Should().ContainSingle().Which;
        exitNode.Type.Should().Be("Exit");
        using var exit = await client.PostAsync($"{path}/nodes/{exitNode.Id}/exit", null);
        exit.StatusCode.Should().Be(HttpStatusCode.OK, because: await exit.Content.ReadAsStringAsync());
        var fight = (await exit.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        fight.HallExitGuardStarted.Should().BeTrue();
        fight.Run.CurrentRoomNumber.Should().Be(1);
        fight.TacticalCombat.Should().NotBeNull();
        fight.TacticalCombat!.Status.Should().Be("Active");
        fight.TacticalCombat.Enemies.Should().ContainSingle()
            .Which.Combatant.SourceDefinitionKey.Should().Be(Run.HallExitGuardEnemyKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NormalHallExitReplacesTheLawAndPersistsItsMechanicalEffect(bool quickAdvance)
    {
        static PalaceLawDefinitionSnapshot Law(string key, string effect) => new(
            Key: key, Name: key, Description: "Effet de salle", Version: "test",
            Status: "Active", Visibility: "Public", Priority: 0, ImpactDomains: ["Combat"],
            Effects: [new(effect, "Run", 1, "Flat", "UntilRoomEnds", "Additive", null, 0, null, null, null)],
            BaseWeight: 1, Rarity: "Commun");
        using var client = CreateClient(environment: "Development", enabled: quickAdvance, includeToken: quickAdvance, hallFixture: true,
            laws: [Law("law.duel", "EnableDuelDamageAsymmetry"), Law("law.sablier", "EnableTurnOrderReverse")],
            scriptedDuelParty: true);
        var entrance = (await StartRunAsync(client)).Run;
        entrance.CurrentRoomNumber.Should().Be(1);
        // DevTools may skip ordinary encounters, never the scripted fight at the first door.
        var first = quickAdvance ? await CrossFirstHallDuelAsync(client, entrance.Id) : entrance;
        var firstLaw = first.ActivePalaceLaws.Should().ContainSingle().Which;
        firstLaw.ExpiresAtRoomId.Should().Be(first.CurrentRoom.Id);
        first.ActiveModifiers!.Should().ContainSingle(modifier => modifier.SourceKey == firstLaw.Key);

        var path = $"/api/v2/runs/{first.Id}";
        RunDto next;
        if (quickAdvance)
        {
            using var advance = await client.PostAsJsonAsync(
                $"/api/dev/v2/runs/{first.Id}/advance-rooms", new { Count = 1 });
            advance.StatusCode.Should().Be(HttpStatusCode.OK, because: await advance.Content.ReadAsStringAsync());
            next = (await advance.Content.ReadFromJsonAsync<DevToolsRunDebugResult>())!.Run;
        }
        else
        {
            next = await CrossFirstHallDuelAsync(client, entrance.Id);
        }
        next.CurrentRoomNumber.Should().Be(first.CurrentRoomNumber + 1);
        var nextLaw = next.ActivePalaceLaws.Should().ContainSingle().Which;
        nextLaw.Key.Should().NotBe(firstLaw.Key);
        nextLaw.ExpiresAtRoomId.Should().Be(next.CurrentRoom.Id);
        next.ActiveModifiers!.Should().NotContain(modifier => modifier.SourceKey == firstLaw.Key);
        var nextModifier = next.ActiveModifiers!.Should().ContainSingle(modifier => modifier.SourceKey == nextLaw.Key).Which;
        nextModifier.Type.Should().Be(nextLaw.Key == "law.sablier" ? "TurnOrderReverse" : "DuelDamageAsymmetry");

        var reloaded = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        reloaded.ActivePalaceLaws.Should().BeEquivalentTo(next.ActivePalaceLaws);
        reloaded.ActiveModifiers.Should().BeEquivalentTo(next.ActiveModifiers);
    }

    [Fact]
    public async Task HallTreasureRequiresAssociatedVictoryAndQueuesExactlyOneCurrencyCredit()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false, hallFixture: true);
        var started = await StartRunAsync(client);
        var initial = started.Run.CurrentRoom;
        var sites = initial.HallTreasures!;
        sites.Count.Should().BeInRange(2, 5);
        sites.Select(treasure => treasure.NodeId).Should().OnlyHaveUniqueItems();
        var site = initial.Nodes.First(node => node.Id == sites.First().NodeId);
        site.Type.Should().Be("Combat");
        site.Row.Should().BeInRange(1, 3);
        sites.Should().OnlyContain(treasure => !treasure.CanClaim);
        var path = $"/api/v2/runs/{started.Run.Id}";
        var treasure = $"{path}/rooms/{initial.Id}/treasure/{site.Id}";
        using var early = await client.PostAsync(treasure, null);
        early.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            run.VisibleHallTreasureNodeIds().Select(id => id.Value).Should().Equal(sites.Select(treasure => treasure.NodeId));
            var room = run.CurrentRoom;
            var target = new NodeId(site.Id);
            var ancestors = new HashSet<NodeId>();
            void WalkBack(NodeId id)
            {
                if (!ancestors.Add(id)) return;
                foreach (var parent in room.GetNode(id).ParentNodeIds) WalkBack(parent);
            }
            WalkBack(target);
            while (room.AvailableNodes.All(node => node.Id != target))
            {
                run.SelectNode(room.AvailableNodes.First(node => ancestors.Contains(node.Id)).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            await repository.UpdateAsync(run, CancellationToken.None);
        }

        using var enter = await client.PostAsync($"{path}/nodes/{site.Id}/enter", null);
        enter.StatusCode.Should().Be(HttpStatusCode.OK, because: await enter.Content.ReadAsStringAsync());
        using var resolve = await client.PostAsync($"{path}/current-event/resolve", null);
        resolve.StatusCode.Should().Be(HttpStatusCode.OK, because: await resolve.Content.ReadAsStringAsync());
        using var during = await client.PostAsync(treasure, null);
        during.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            var combat = run.RequireActiveTacticalCombat();
            foreach (var enemy in combat.Enemies) enemy.ApplyDamage(int.MaxValue);
            combat.CompleteIfAllEnemiesDefeated();
            run.CompleteActiveCombat();
            run.CanClaimHallTreasure(new NodeId(site.Id)).Should().BeFalse("the player has not yet returned to exploration");
            await repository.UpdateAsync(run, CancellationToken.None);
        }

        using var progress = await client.PostAsync($"{path}/progress", null);
        progress.StatusCode.Should().Be(HttpStatusCode.OK, because: await progress.Content.ReadAsStringAsync());
        var ready = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        ready.CurrentRoom.HallTreasures.Should().ContainSingle(entry => entry.CanClaim)
            .Which.NodeId.Should().Be(site.Id);
        using var wrongNode = await client.PostAsync($"{path}/rooms/{initial.Id}/treasure/{Guid.NewGuid()}", null);
        wrongNode.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var claimed = await client.PostAsync(treasure, null);
        claimed.StatusCode.Should().Be(HttpStatusCode.OK, because: await claimed.Content.ReadAsStringAsync());
        var receipt = await claimed.Content.ReadFromJsonAsync<ClaimHallTreasureResponse>();
        receipt!.PalaceShardsAwarded.Should().Be(15);
        receipt.Run.CurrentRoom.HallTreasures.Should().NotContain(entry => entry.NodeId == site.Id);
        using var duplicate = await client.PostAsync(treasure, null);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var after = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        after.CurrentRoom.HallTreasures.Should().BeEquivalentTo(ready.CurrentRoom.HallTreasures!.Where(entry => entry.NodeId != site.Id));
        using var creditScope = _factory.Services.CreateScope();
        var db = creditScope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
        db.Database.HasPendingModelChanges().Should().BeFalse();
        var credits = await db.OutboxMessages.Where(message => message.Id == site.Id).ToListAsync();
        var credit = credits.Should().ContainSingle().Which;
        credit.Type.Should().Be(nameof(HallTreasurePalaceShardsIntegrationEvent));
        JsonSerializer.Deserialize<HallTreasurePalaceShardsIntegrationEvent>(credit.PayloadJson)
            .Should().Be(new HallTreasurePalaceShardsIntegrationEvent(site.Id, started.Run.Id, started.Run.PlayerId, 15));
        after.CurrentRoom.Id.Should().Be(ready.CurrentRoom.Id);
        after.CurrentRoom.CurrentNodeDepth.Should().Be(ready.CurrentRoom.CurrentNodeDepth);
        after.CurrentRoom.AvailableNodes.Select(node => node.Id).Should()
            .Equal(ready.CurrentRoom.AvailableNodes.Select(node => node.Id));
        after.InventoryItems.Should().BeEquivalentTo(ready.InventoryItems);
        after.PendingRewardOfferId.Should().BeNull();
    }

    [Fact]
    public async Task HallExitCampIsOptionalHealsOnceAndDoesNotAdvanceTheGraph()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: false, hallFixture: true);
        var started = await StartRunAsync(client);
        var path = $"/api/v2/runs/{started.Run.Id}";
        var camp = $"{path}/rooms/{started.Run.CurrentRoom.Id}/exit-rest";
        using var early = await client.PostAsync(camp, null);
        early.StatusCode.Should().Be(HttpStatusCode.Conflict);

        int expectedHp;
        Guid doorId;
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            var room = run.CurrentRoom;
            while (room.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
            {
                run.SelectNode(room.AvailableNodes.First(n => n.EventType == NodeEventType.Combat).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            room.Nodes.Where(n => n.EventType == NodeEventType.Rest).Should().ContainSingle()
                .Which.Row.Should().BeInRange(1, 3);
            doorId = room.AvailableNodes.Single().Id.Value;
            run.ApplyVitalityLoss(run.MaxHp / 2);
            expectedHp = run.CurrentHp + (int)Math.Round(run.MaxHp * 0.25);
            await repository.UpdateAsync(run, CancellationToken.None);
        }

        var ready = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        ready.CurrentRoom.CanUseHallExitRest.Should().BeTrue();
        using var used = await client.PostAsync(camp, null);
        used.StatusCode.Should().Be(HttpStatusCode.OK, because: await used.Content.ReadAsStringAsync());
        using var duplicate = await client.PostAsync(camp, null);
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var reloaded = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        reloaded.CurrentRoom.Id.Should().Be(ready.CurrentRoom.Id);
        reloaded.CurrentRoom.CurrentNodeDepth.Should().Be(ready.CurrentRoom.CurrentNodeDepth);
        reloaded.CurrentRoom.State.Should().Be(ready.CurrentRoom.State);
        reloaded.CurrentRoom.AvailableNodes.Should().ContainSingle().Which.Id.Should().Be(doorId);
        reloaded.CurrentRoom.CanUseHallExitRest.Should().BeFalse();
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None))!;
            run.CurrentHp.Should().Be(expectedHp);
        }
        using var exit = await client.PostAsync($"{path}/nodes/{doorId}/exit", null);
        exit.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FirstHallDoorReusesGuardAndPersistsTheScriptedDefeatWithoutOpening()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true, hallFixture: true, scriptedDuelParty: true);
        var started = (await StartRunAsync(client)).Run;
        started.CurrentRoom.HallExitGuard.Should().Be("Waiting");
        var path = $"/api/v2/runs/{started.Id}";
        var exitNode = started.CurrentRoom.Nodes.Single(n => n.Type == "Exit" && n.Lane == Room.HallMainExitLane);
        var door = $"{path}/nodes/{exitNode.Id}/exit";
        using var early = await client.PostAsync(door, null);
        early.IsSuccessStatusCode.Should().BeFalse("the actual final path must be reached first");

        using var advance = await client.PostAsync($"/api/dev/v2/runs/{started.Id}/advance-room", null);
        advance.StatusCode.Should().Be(HttpStatusCode.OK, because: await advance.Content.ReadAsStringAsync());
        var stopped = (await advance.Content.ReadFromJsonAsync<DevToolsRunDebugResult>())!;
        stopped.Run.CurrentRoomNumber.Should().Be(1);
        stopped.Run.CurrentRoom.AvailableNodes.Should().ContainSingle().Which.Id.Should().Be(exitNode.Id);

        using var open = await client.PostAsync(door, null);
        open.StatusCode.Should().Be(HttpStatusCode.OK, because: await open.Content.ReadAsStringAsync());
        var fight = (await open.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        fight.HallExitGuardStarted.Should().BeTrue();
        fight.Run.CurrentRoom.Id.Should().Be(started.CurrentRoom.Id);
        fight.Run.CurrentRoom.State.Should().Be("NodeSelected");
        fight.Run.CurrentRoom.HallExitGuard.Should().Be("Waiting");
        fight.Run.EnemyRoomStatBonusPercent.Should().Be(0);
        fight.Run.ActiveCombatId.Should().Be(fight.TacticalCombat!.Id);
        var enemy = fight.TacticalCombat.Enemies.Should().ContainSingle().Which.Combatant;
        enemy.SourceDefinitionKey.Should().Be(Run.HallExitGuardEnemyKey);
        enemy.Skills.Should().BeEmpty();
        fight.TacticalCombat.Enemies.Single().Level.Should().Be(21);
        fight.TacticalCombat.Enemies.Single().Combatant.Rarity.Should().Be("Legendary");
        fight.TacticalCombat.CanFlee.Should().BeFalse();

        var resumed = (await client.GetFromJsonAsync<TacticalCombatRuntimeDto>($"{path}/tactical-combat"))!;
        resumed.Id.Should().Be(fight.TacticalCombat.Id);
        resumed.Enemies.Single().Combatant.Id.Should().Be(enemy.Id);
        using var repeat = await client.PostAsync(door, null);
        repeat.StatusCode.Should().Be(HttpStatusCode.OK, because: await repeat.Content.ReadAsStringAsync());
        var replay = (await repeat.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        replay.HallExitGuardStarted.Should().BeFalse();
        replay.TacticalEvents.Should().BeNull();
        replay.TacticalCombat!.Id.Should().Be(resumed.Id);

        using var flee = await client.PostAsJsonAsync($"{path}/tactical-combat/flee",
            new { ActorId = resumed.ActiveCombatantId });
        flee.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var battle = resumed;
        resumed.Allies.Should().HaveCount(4);
        var heroes = resumed.Allies.Select(ally => ally.Combatant.Id).ToHashSet();
        var seen = new HashSet<Guid>();
        TacticalCombatResponse? rewritten = null;
        for (var turn = 0; turn < heroes.Count; turn++)
        {
            var actor = battle.ActiveCombatantId!.Value;
            heroes.Should().Contain(actor);
            seen.Add(actor).Should().BeTrue();
            var analyst = battle.Allies.Single(ally => ally.Combatant.Id == actor)
                .Combatant.SourceDefinitionKey == "character.thomas";
            using var cast = await client.PostAsJsonAsync($"{path}/tactical-combat/skill",
                new { SkillKey = analyst ? ThomasTalents.Analyst : "action.basic.attack",
                    TargetCombatantId = enemy.Id, ActorId = actor });
            cast.StatusCode.Should().Be(HttpStatusCode.OK, because: await cast.Content.ReadAsStringAsync());
            rewritten = (await cast.Content.ReadFromJsonAsync<TacticalCombatResponse>())!;
            battle = rewritten.Combat;
            if (analyst)
            {
                rewritten.Events.Should().Contain(evt => evt.Kind == "HimlitAnalysisObscured" && evt.ActorId == enemy.Id);
                battle.Enemies.Single().CanInspect.Should().BeTrue("the mechanical analysis mark still applies");
            }
        }
        seen.Should().BeEquivalentTo(heroes);
        battle.Status.Should().Be("ScriptedDefeat");
        battle.ActiveCombatantId.Should().BeNull();
        battle.Allies.Should().OnlyContain(ally => ally.Combatant.CurrentVitality == 1);
        rewritten!.Run.PendingRewardOfferId.Should().BeNull();
        rewritten.Run.CurrentRoom.HallExitGuard.Should().Be("Waiting");
        var cues = (rewritten.Events ?? []).Where(e => e.Kind.StartsWith("HimlitRewrite")).ToArray();
        cues.First().Kind.Should().Be("HimlitRewriteStart");
        cues[^3].Kind.Should().Be("HimlitRewriteDialogue");
        cues[^2].Kind.Should().Be("HimlitRewriteWave");
        cues[^1].Kind.Should().Be("HimlitRewriteComplete");
        cues.Where(e => e.Kind == "HimlitRewriteDistortion")
            .Should().OnlyContain(e => e.RankChanges == null || e.RankChanges.All(change => change.PreviousRank != change.Rank));
        var afterReload = (await client.GetFromJsonAsync<TacticalCombatRuntimeDto>($"{path}/tactical-combat"))!;
        afterReload.Status.Should().Be("ScriptedDefeat");
        afterReload.ActiveCombatantId.Should().BeNull();
        afterReload.Allies.Should().OnlyContain(ally => ally.Combatant.CurrentVitality == 1);
        using var exitAgain = await client.PostAsync(door, null);
        var frozen = (await exitAgain.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        frozen.HallExitGuardStarted.Should().BeFalse();
        frozen.TacticalCombat!.Id.Should().Be(resumed.Id);
        frozen.Run.CurrentRoomNumber.Should().Be(1);

        using var wrong = await client.PostAsync($"{door}?completedDuelId={Guid.NewGuid()}", null);
        wrong.IsSuccessStatusCode.Should().BeFalse();
        var pending = (await client.GetFromJsonAsync<TacticalCombatRuntimeDto>($"{path}/tactical-combat"))!;
        pending.Id.Should().Be(resumed.Id);

        var acknowledge = $"{door}?completedDuelId={resumed.Id}";
        using var finish = await client.PostAsync(acknowledge, null);
        finish.StatusCode.Should().Be(HttpStatusCode.OK, because: await finish.Content.ReadAsStringAsync());
        var next = (await finish.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        next.Run.CurrentRoomNumber.Should().Be(2);
        next.Run.CurrentRoom.Id.Should().NotBe(frozen.Run.CurrentRoom.Id);
        next.Run.Status.Should().Be("Active");
        next.Run.Outcome.Should().BeNull();
        next.Run.ActiveCombatId.Should().BeNull();
        next.Run.PendingRewardOfferId.Should().BeNull();
        next.Run.Party!.Members.Should().HaveCount(4).And.OnlyContain(ally => ally.CurrentVitality == 1);
        next.Run.InventoryItems.Should().BeEquivalentTo(frozen.Run.InventoryItems);
        next.TacticalCombat.Should().BeNull();

        using var retry = await client.PostAsync(acknowledge, null);
        retry.StatusCode.Should().Be(HttpStatusCode.OK, because: await retry.Content.ReadAsStringAsync());
        var alreadyAdvanced = (await retry.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        alreadyAdvanced.Run.CurrentRoom.Id.Should().Be(next.Run.CurrentRoom.Id);
        alreadyAdvanced.Run.Revision.Should().Be(next.Run.Revision);
        alreadyAdvanced.Run.ActiveCombatId.Should().BeNull();
    }

    private async Task<RunDto> CrossFirstHallDuelAsync(HttpClient client, Guid id)
    {
        Guid exit;
        using (var scope = _factory.Services.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = (await repository.GetByIdAsync(new RunId(id), CancellationToken.None))!;
            while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
            {
                run.SelectNode(run.CurrentRoom.AvailableNodes.First(n => n.EventType == NodeEventType.Combat).Id.Value);
                run.ResolveCurrentEvent();
                run.ProgressCurrentRoom();
            }
            exit = run.CurrentRoom.AvailableNodes.Single().Id.Value;
            await repository.UpdateAsync(run, CancellationToken.None);
        }
        var path = $"/api/v2/runs/{id}";
        using var entry = await client.PostAsync($"{path}/nodes/{exit}/exit", null);
        entry.StatusCode.Should().Be(HttpStatusCode.OK, because: await entry.Content.ReadAsStringAsync());
        var opened = (await entry.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!;
        opened.HallExitGuardStarted.Should().BeTrue();
        var battle = opened.TacticalCombat!;
        var opponent = battle.Enemies.Should().ContainSingle().Which.Combatant;
        for (var turn = 0; turn < battle.Allies.Count; turn++)
        {
            var actor = battle.ActiveCombatantId!.Value;
            battle.Allies.Should().Contain(ally => ally.Combatant.Id == actor);
            using var strike = await client.PostAsJsonAsync($"{path}/tactical-combat/skill",
                new { SkillKey = "action.basic.attack", TargetCombatantId = opponent.Id, ActorId = actor });
            strike.StatusCode.Should().Be(HttpStatusCode.OK, because: await strike.Content.ReadAsStringAsync());
            battle = (await strike.Content.ReadFromJsonAsync<TacticalCombatResponse>())!.Combat;
        }
        battle.Status.Should().Be("ScriptedDefeat");
        using var conclude = await client.PostAsync($"{path}/nodes/{exit}/exit?completedDuelId={battle.Id}", null);
        conclude.StatusCode.Should().Be(HttpStatusCode.OK, because: await conclude.Content.ReadAsStringAsync());
        var next = (await conclude.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!.Run;
        next.CurrentRoomNumber.Should().Be(2);
        next.ActiveCombatId.Should().BeNull();
        return next;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Hall_run_can_leave_room_eleven_and_reload_at_twelve(bool throughDoor)
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true,
            hallFixture: true, scriptedDuelParty: true);
        var run = await StartRunAsync(client);
        var path = $"/api/v2/runs/{run.Run.Id}";
        var debugPath = $"/api/dev/v2/runs/{run.Run.Id}";
        await CrossFirstHallDuelAsync(client, run.Run.Id);
        using var first = await client.PostAsJsonAsync($"{debugPath}/advance-rooms", new { Count = 9 });
        first.StatusCode.Should().Be(HttpStatusCode.OK, because: await first.Content.ReadAsStringAsync());
        var eleven = (await first.Content.ReadFromJsonAsync<DevToolsRunDebugResult>())!.Run;
        eleven.CurrentRoomNumber.Should().Be(11);
        eleven.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);

        if (throughDoor)
        {
            // Stand at the door using the real generated graph and persisted run,
            // without making the HTTP test play five full battles.
            using var scope = _factory.Services.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var atDoor = (await repository.GetByIdAsync(new RunId(run.Run.Id), CancellationToken.None))!;
            while (atDoor.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit || atDoor.CurrentRoom.IsHallSideExit(n)))
            {
                atDoor.SelectNode(atDoor.CurrentRoom.AvailableNodes.First(n => n.EventType != NodeEventType.Exit).Id.Value);
                atDoor.ResolveCurrentEvent();
                atDoor.ProgressCurrentRoom();
            }
            var exitId = atDoor.CurrentRoom.AvailableNodes.Single(n => n.EventType == NodeEventType.Exit && !atDoor.CurrentRoom.IsHallSideExit(n)).Id.Value;
            await repository.UpdateAsync(atDoor, CancellationToken.None);
            using var exit = await client.PostAsync($"{path}/nodes/{exitId}/exit", null);
            exit.StatusCode.Should().Be(HttpStatusCode.OK, because: await exit.Content.ReadAsStringAsync());
            (await exit.Content.ReadFromJsonAsync<ConfirmRoomExitResponse>())!.Run.CurrentRoomNumber.Should().Be(12);
        }
        else
        {
            using var next = await client.PostAsync($"{debugPath}/advance-room", null);
            next.StatusCode.Should().Be(HttpStatusCode.OK, because: await next.Content.ReadAsStringAsync());
            (await next.Content.ReadFromJsonAsync<DevToolsRunDebugResult>())!.Run.CurrentRoomNumber.Should().Be(12);
        }

        var reloaded = (await client.GetFromJsonAsync<GetRunByIdResponse>(path))!.Run;
        reloaded.CurrentRoomNumber.Should().Be(12);
        reloaded.EnemyRoomStatBonusPercent.Should().Be(22);
        reloaded.CurrentRoom.CatalogRoomKey.Should().Be(Room.HallCatalogKey);
        reloaded.CurrentRoom.AvailableNodes.Should().NotBeEmpty();
    }

    [Fact]
    public async Task StartCombatScenario_ShouldLaunchARealUnratedTacticalCombat()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true,
            hallFixture: true, laws: []);
        var run = await StartRunAsync(client);

        var response = await client.PostAsync(
            $"/api/dev/v2/runs/{run.Run.Id}/combat-scenarios/start", null);
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);
        var payload = await response.Content.ReadFromJsonAsync<DevToolsCombatScenarioResult>();

        payload.Should().NotBeNull();
        payload!.Run.ActiveCombatId.Should().NotBeNull();
        payload.EncounterDraft.RiskLevel.Should().Be(0);
        payload.EncounterDraft.DifficultyMultiplier.Should().Be(1);
        payload.Combat.Id.Should().Be(payload.Run.ActiveCombatId!.Value.ToString());
        payload.Combat.Enemies.Should().NotBeEmpty();
    }

    [Fact]
    public async Task StartCombatScenario_ShouldRejectASecondCombatWhileOneIsActive()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartRunAsync(client);
        var endpoint = $"/api/dev/v2/runs/{run.Run.Id}/combat-scenarios/start";

        var first = await client.PostAsync(endpoint, null);
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var second = await client.PostAsync(endpoint, null);

        second.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task StandaloneSpellEndpointsAreRetiredEvenForAuthorizedDevelopmentSessions()
    {
        using var client = CreateClient(environment: "Development", enabled: true, includeToken: true);
        var run = await StartRunAsync(client);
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
        bool hallFixture = false,
        IReadOnlyCollection<PalaceLawDefinitionSnapshot>? laws = null,
        bool scriptedDuelParty = false)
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
            if (scriptedDuelParty)
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IPlayerRunSnapshotGateway>();
                    services.AddSingleton<IPlayerRunSnapshotGateway>(new ScriptedDuelPartyGateway());
                });
            if (hallFixture)
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<ICatalogContentGateway>();
                    services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
                    {
                        RoomDefinitions = [new CatalogRoomDefinition(Room.HallCatalogKey, "Hall", "", null,
                            "Palais intérieur", "Common", "Welcome", 0, int.MaxValue, 1, null, null, null,
                            null, null, false, "palais", true, false, [])],
                        WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", Room.HallCatalogKey)],
                        ActivePalaceLawDefinitions = laws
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

    private sealed class ScriptedDuelPartyGateway : IPlayerRunSnapshotGateway
    {
        public async Task<PlayerRunSnapshot> GetRunSnapshotAsync(Guid playerId, CancellationToken cancellationToken)
        {
            var snapshot = await new TestPlayerRunSnapshotGateway().GetRunSnapshotAsync(playerId, cancellationToken);
            var main = snapshot.Characters.Single();
            PlayerRunSnapshotCharacter Hero(string key, string displayName) => main with
            {
                CharacterId = Guid.NewGuid(), DefinitionKey = key, DisplayName = displayName,
                Stats = main.Stats with { Mana = 30, MagicAttack = 100 },
            };
            return snapshot with
            {
                Characters = [main, Hero("character.mina", "Mina"), Hero("character.mane", "Mané"),
                    Hero("character.thomas", "Thomas")],
            };
        }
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
