using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;

namespace Leds.GameEngine.IntegrationTests.Controllers;

public sealed class TraversalAvailabilityTests
{
    [Theory]
    [InlineData("GET", "/api/v2/runs/11111111-1111-1111-1111-111111111111")]
    [InlineData("POST", "/api/v2/runs")]
    [InlineData("POST", "/api/v2/runs/11111111-1111-1111-1111-111111111111/resume")]
    [InlineData("POST", "/api/v2/runs/11111111-1111-1111-1111-111111111111/abandon")]
    [InlineData("POST", "/api/v2/runs/11111111-1111-1111-1111-111111111111/tactical-combat/counter-guard")]
    [InlineData("POST", "/api/dev/v2/sandboxes/reset")]
    [InlineData("POST", "/api/dev/v2/runs/11111111-1111-1111-1111-111111111111/advance-room")]
    public async Task DraftBlocksTraversalsBeforeAnyHandlerCanMutateThem(string method, string path)
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("traversals_suspended", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task StatusAndServiceHealthRemainAvailableInDraft()
    {
        using var factory = CreateFactory();
        using var client = CreateClient(factory);
        var status = await client.GetFromJsonAsync<JsonElement>("/api/v2/traversal-availability");
        Assert.False(status.GetProperty("enabled").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(status.GetProperty("message").GetString()));
        Assert.True((await client.GetAsync("/health/live")).IsSuccessStatusCode);
    }

    [Theory]
    [InlineData("POST", "/api/v2/runs")]
    [InlineData("POST", "/api/dev/v2/sandboxes/from-hall/11111111-1111-1111-1111-111111111111")]
    [InlineData("GET", "/api/v2/hall-spatial-preview")]
    [InlineData("POST", "/api/v2/runs/11111111-1111-1111-1111-111111111111/resume")]
    public async Task LegacyConfigurationCannotReactivateRetiredPalace(string method, string path)
    {
        using var factory = CreateFactory().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("CatalogContent:RunsEnabled", "true");
            builder.UseSetting("CatalogContent:PublishHallCombatLoop", "true");
        });
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Gone, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("palace_retired", body.GetProperty("code").GetString());
        var status = await client.GetFromJsonAsync<JsonElement>("/api/v2/traversal-availability");
        Assert.False(status.GetProperty("enabled").GetBoolean());
        Assert.True(status.GetProperty("legacyPalaceRetired").GetBoolean());
        Assert.False(status.GetProperty("hallCombatLoop").GetBoolean());
        Assert.DoesNotContain(factory.Services.GetServices<IBossBehavior>(), b => b.BossKey.StartsWith("canon.enemy.", StringComparison.OrdinalIgnoreCase));
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("Authentication:Jwt:SigningKey", "traversal-availability-test-key-not-for-production");
            builder.UseSetting("Outbox:DispatcherEnabled", "false");
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
}
