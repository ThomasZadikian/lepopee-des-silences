using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using FluentValidation;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.GetRunById;
using Leds.GameEngine.Application.Runs.GetOpenRunForPlayer;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Runs;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunBoundaryTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Owned_spatial_run_is_readable_but_legacy_commands_cannot_change_it()
    {
        factory.ResetDatabase();
        using var host = EnabledHost();
        using var owner = OwnerClient(host);
        var run = await StartSpatialAsync(host);
        run.ExplorationMode.Should().Be("spatial");
        var root = $"/api/v2/runs/{run.Id}";
        var node = run.CurrentRoom.AvailableNodes.First();
        var emptyBody = new { };
        var blocked = new[]
        {
            $"{root}/nodes/{node.Id}/enter",
            $"{root}/nodes/{node.Id}/exit",
            $"{root}/current-event/resolve",
            $"{root}/current-event/choice",
            $"{root}/progress",
            $"{root}/exit-mid-room",
            $"{root}/save-and-exit",
            $"{root}/rooms/{run.CurrentRoom.Id}/entrance-merchant",
            $"{root}/rooms/{run.CurrentRoom.Id}/exit-rest",
            $"{root}/rooms/{run.CurrentRoom.Id}/treasure/{node.Id}",
            $"{root}/palace/interactions",
            $"{root}/rewards/select",
            $"{root}/permanent-items/confirm",
            $"{root}/tactical-combat/skill",
            $"{root}/tactical-combat/flee",
            $"/api/dev/v2/runs/{run.Id}/combat-scenarios/start",
            $"/api/dev/v2/sandboxes/from-hall/{run.Id}",
        };

        owner.DefaultRequestHeaders.Add("X-Leds-DevTools-Token", GameEngineApiFactory.DevToolsToken);
        foreach (var endpoint in blocked)
        {
            using var response = await owner.PostAsJsonAsync(endpoint, emptyBody);
            response.StatusCode.Should().Be(HttpStatusCode.Conflict,
                because: $"{endpoint} must be stopped before reaching gameplay: {await response.Content.ReadAsStringAsync()}");
            (await response.Content.ReadAsStringAsync()).Should().Contain("spatial_action_required");
        }
        using var reloaded = await owner.GetAsync(root);
        reloaded.StatusCode.Should().Be(HttpStatusCode.OK, because: await reloaded.Content.ReadAsStringAsync());
        var persisted = (await reloaded.Content.ReadFromJsonAsync<GetRunByIdResponse>())!.Run;
        persisted.ExplorationMode.Should().Be("spatial");
        persisted.Revision.Should().Be(run.Revision);
        persisted.PendingRewardOfferId.Should().BeNull();
        persisted.ActiveCombatId.Should().BeNull();
        persisted.CurrentRoom.Id.Should().Be(run.CurrentRoom.Id);
        persisted.CurrentRoom.CurrentNodeDepth.Should().Be(run.CurrentRoom.CurrentNodeDepth);
        persisted.CurrentRoom.AvailableNodes.Select(current => current.Id)
            .Should().BeEquivalentTo(run.CurrentRoom.AvailableNodes.Select(current => current.Id));
    }

    [Fact]
    public async Task Another_account_cannot_read_or_abandon_the_spatial_run_but_its_owner_can_recover()
    {
        factory.ResetDatabase();
        using var host = EnabledHost();
        using var owner = OwnerClient(host);
        var run = await StartSpatialAsync(host);
        var root = $"/api/v2/runs/{run.Id}";
        // Use the same TestServer and a different authenticated subject.
        using var foreign = host.CreateClient();
        foreign.DefaultRequestHeaders.Add("X-Test-Role", "Developer");
        foreign.DefaultRequestHeaders.Add("X-Test-Player-Id", Guid.NewGuid().ToString());

        using var anonymous = host.CreateClient();
        using var hiddenFromAnonymous = await anonymous.GetAsync(root);
        hiddenFromAnonymous.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var hiddenRun = await foreign.GetAsync(root);
        hiddenRun.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var hiddenAbandon = await foreign.PostAsync($"{root}/abandon", null);
        hiddenAbandon.StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var guessed = await foreign.GetAsync($"/api/v2/runs/open?playerId={run.PlayerId}");
        guessed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await guessed.Content.ReadFromJsonAsync<GetOpenRunForPlayerResponse>())!.Run.Should().BeNull();
        using var ownOpen = await owner.GetAsync($"/api/v2/runs/open?playerId={run.PlayerId}");
        (await ownOpen.Content.ReadFromJsonAsync<GetOpenRunForPlayerResponse>())!.Run!.Id.Should().Be(run.Id);

        // Turning off creation does not convert an already saved spatial run.
        using var noNewSpatialRuns = factory.WithWebHostBuilder(_ => { });
        using var recoveredOwner = OwnerClient(noNewSpatialRuns);
        using var stillProtected = await recoveredOwner.PostAsync($"{root}/progress", null);
        stillProtected.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var abandoned = await recoveredOwner.PostAsync($"{root}/abandon", null);
        abandoned.StatusCode.Should().Be(HttpStatusCode.OK, because: await abandoned.Content.ReadAsStringAsync());
        using var noOpen = await owner.GetAsync($"/api/v2/runs/open?playerId={run.PlayerId}");
        (await noOpen.Content.ReadFromJsonAsync<GetOpenRunForPlayerResponse>())!.Run.Should().BeNull();
    }

    [Fact]
    public async Task Public_start_still_creates_a_legacy_run_even_with_a_spatial_mode_in_the_body()
    {
        using var owner = factory.CreateClient();
        using var response = await owner.PostAsJsonAsync("/api/v2/runs",
            new { PlayerId = GameEngineApiFactory.TestPlayerId, ExplorationMode = "spatial" });
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: await response.Content.ReadAsStringAsync());
        var run = (await response.Content.ReadFromJsonAsync<StartRunResponse>())!.Run;
        run.ExplorationMode.Should().Be("legacyNode");
        using var entered = await owner.PostAsync(
            $"/api/v2/runs/{run.Id}/nodes/{run.CurrentRoom.AvailableNodes.First().Id}/enter", null);
        entered.StatusCode.Should().Be(HttpStatusCode.OK, because: await entered.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Internal_start_rejects_spatial_runs_without_development_opt_in()
    {
        using var owner = factory.CreateClient();
        var attempt = () => StartSpatialAsync(factory);
        await attempt.Should().ThrowAsync<ValidationException>()
            .WithMessage("*Starting a spatial exploration run is disabled*");
    }

    [Fact]
    public async Task Menu_start_cannot_save_a_spatial_run_when_the_catalogue_has_no_spatial_hall()
    {
        factory.ResetDatabase();
        using var unbound = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["HallSpatialRun:Enabled"] = "true" })));
        using var owner = OwnerClient(unbound);
        using var rejected = await owner.PostAsJsonAsync("/api/v2/runs", new { PlayerId = GameEngineApiFactory.TestPlayerId });
        rejected.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var open = await owner.GetAsync($"/api/v2/runs/open?playerId={GameEngineApiFactory.TestPlayerId}");
        (await open.Content.ReadFromJsonAsync<GetOpenRunForPlayerResponse>())!.Run.Should().BeNull();
    }

    private WebApplicationFactory<Program> EnabledHost() => SpatialRunHallNavigationEndpointTests.HallHost(factory);

    private static HttpClient OwnerClient(WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Developer");
        return client;
    }

    private static async Task<RunDto> StartSpatialAsync(WebApplicationFactory<Program> host)
    {
        using var scope = host.Services.CreateScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        var result = await sender.Send(new StartRunCommand(GameEngineApiFactory.TestPlayerId,
            ExplorationMode: ExplorationMode.Spatial));
        return result.Run;
    }
}
