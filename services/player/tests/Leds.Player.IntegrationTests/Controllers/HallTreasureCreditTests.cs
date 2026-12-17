using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using Leds.Player.Application.Players;
using Leds.Player.Application.Players.CreatePlayerProfile;
using Microsoft.AspNetCore.Hosting;

namespace Leds.Player.IntegrationTests.Controllers;

[Collection("PlayerApi")]
public sealed class HallTreasureCreditTests(PlayerApiFactory factory)
{
    [Fact]
    public async Task HallTreasureProjection_CreditsEachDistinctSiteExactlyOnce()
    {
        const string endpoint = "/api/v2/internal/projections/run-outcomes";
        var serviceKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var configured = factory.WithWebHostBuilder(builder =>
            builder.UseSetting("Authentication:InternalServiceKey", serviceKey));
        using var client = configured.CreateClient();
        using var created = await client.PostAsJsonAsync("/api/v2/players", new { DisplayName = "Hall Treasure Test" });
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var profile = (await created.Content.ReadFromJsonAsync<CreatePlayerProfileResponse>())!.Profile;
        var runId = Guid.NewGuid();
        client.DefaultRequestHeaders.Add("X-Leds-Player-Service-Key", serviceKey);

        async Task Deliver(Guid nodeId)
        {
            using var response = await client.PostAsJsonAsync(endpoint, new
            {
                EventId = nodeId,
                Type = "HallTreasurePalaceShardsIntegrationEvent",
                EventVersion = "v1",
                OccurredAtUtc = DateTime.UtcNow,
                PayloadJson = JsonSerializer.Serialize(new { NodeId = nodeId, RunId = runId, PlayerId = profile.Id, Amount = 15 })
            });
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        var first = Guid.NewGuid();
        await Deliver(first);
        await Deliver(first);
        await Deliver(Guid.NewGuid());

        var after = await client.GetFromJsonAsync<PlayerProfileDto>($"/api/v2/players/{profile.Id}");
        after!.Progression.PalaceShardCount.Should().Be(profile.Progression.PalaceShardCount + 30);
    }
}
