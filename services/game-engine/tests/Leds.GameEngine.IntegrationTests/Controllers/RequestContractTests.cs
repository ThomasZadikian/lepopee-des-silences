using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Leds.GameEngine.Api.Controllers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Leds.GameEngine.Application.DevTools;

namespace Leds.GameEngine.IntegrationTests.Controllers;

public sealed class RequestContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Guid Id = Guid.Parse("cd367f29-99b9-4959-a8f7-a8c0b4415b42");

    [Fact]
    public void RequiredValueTypesCannotSilentlyBecomeZeroOrEmptyGuid()
    {
        AssertRequired(new StartRunRequest(Id), "playerId");
        AssertRequired(new ArmCounterGuardRequest(Id), "actorId");
        AssertRequired(new SelectRewardRequest(Id), "choiceId");
        AssertRequired(new SwapGroundItemRequest(Id), "heldItemId");
        AssertRequired(new UseTacticalItemRequest(Id), "itemId");
        AssertRequired(new PourRunItemLiquidRequest(Id), "liquidItemId");
    }

    [Fact]
    public void UnitTargetIdsAndOptionalSkillConfirmationKeepTheirSemantics()
    {
        var request = JsonSerializer.Deserialize<UseTacticalSkillRequest>(
            JsonSerializer.Serialize(new { skillKey = "skill.basic.strike", targetCombatantId = Id }), JsonOptions);
        Assert.Equal(Id, request!.TargetCombatantId);
        Assert.False(request.ConfirmVitalitySacrifice);
    }

    [Fact]
    public async Task StartRunWithoutPlayerIdReturnsModelBindingError()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<LegacyPalaceArchiveExecution>();
                services.AddSingleton(new LegacyPalaceArchiveExecution(true));
            });
            builder.UseSetting("Authentication:Jwt:SigningKey", "request-contract-test-jwt-key-not-for-production");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["CatalogContent:RunsEnabled"] = "true",
                    ["Outbox:DispatcherEnabled"] = "false"
                }));
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        using var response = await client.PostAsJsonAsync("/api/v2/runs", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(body.TryGetProperty("errors", out var errors));
        Assert.Equal(JsonValueKind.Object, errors.ValueKind);
    }

    [Fact]
    public async Task CounterGuardRequiresAuthenticationEvenWhenTraversalsEnabled()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<LegacyPalaceArchiveExecution>();
                services.AddSingleton(new LegacyPalaceArchiveExecution(true));
            });
            builder.UseSetting("Authentication:Jwt:SigningKey", "request-contract-test-jwt-key-not-for-production");
            builder.UseSetting("CatalogContent:RunsEnabled", "true");
            builder.UseSetting("Outbox:DispatcherEnabled", "false");
        });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        using var response = await client.PostAsJsonAsync($"/api/v2/runs/{Id}/tactical-combat/counter-guard",
            new ArmCounterGuardRequest(Id));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static void AssertRequired<T>(T request, params string[] fields)
    {
        var json = JsonSerializer.SerializeToNode(request, JsonOptions)!.AsObject();
        Assert.Equal(request, json.Deserialize<T>(JsonOptions));
        foreach (var field in fields)
        {
            var withoutField = json.DeepClone().AsObject();
            Assert.True(withoutField.Remove(field));
            Assert.Throws<JsonException>(() => withoutField.Deserialize<T>(JsonOptions));
        }
    }
}
