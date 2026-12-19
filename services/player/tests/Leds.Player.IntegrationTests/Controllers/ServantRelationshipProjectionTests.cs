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
public sealed class ServantRelationshipProjectionTests(PlayerApiFactory factory)
{
    [Fact]
    public async Task InternalOutboxProjectionPersistsBothFactsAndPaysOnlyOnce()
    {
        var key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        using var configured = factory.WithWebHostBuilder(builder => builder.UseSetting("Authentication:InternalServiceKey", key));
        using var client = configured.CreateClient();
        using var create = await client.PostAsJsonAsync("/api/v2/players", new { DisplayName = "Servant Test" });
        create.StatusCode.Should().Be(HttpStatusCode.Created);
        var profile = (await create.Content.ReadFromJsonAsync<CreatePlayerProfileResponse>())!.Profile;
        var firstRun = Guid.NewGuid();
        var laterRun = Guid.NewGuid();
        var reportTime = DateTimeOffset.UtcNow;
        var helpTime = reportTime.AddHours(-2);
        client.DefaultRequestHeaders.Add("X-Leds-Player-Service-Key", key);

        async Task Deliver(Guid eventId, string type, object payload)
        {
            using var response = await client.PostAsJsonAsync("/api/v2/internal/projections/run-outcomes", new
            {
                EventId = eventId, Type = type, EventVersion = "v1", OccurredAtUtc = DateTime.UtcNow,
                PayloadJson = JsonSerializer.Serialize(payload)
            });
            response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        }

        await Deliver(Guid.NewGuid(), "ServantRelationshipFactIntegrationEvent",
            new { RunId = laterRun, PlayerId = profile.Id, Choice = "report", OccurredAtUtc = reportTime });
        var help = new { RunId = firstRun, PlayerId = profile.Id, Choice = "help", OccurredAtUtc = helpTime };
        await Deliver(Guid.NewGuid(), "ServantRelationshipFactIntegrationEvent", help);
        await Deliver(Guid.NewGuid(), "ServantRelationshipFactIntegrationEvent", help);

        var path = $"/api/v2/players/{profile.Id}";
        var before = (await client.GetFromJsonAsync<PlayerProfileDto>(path))!;
        before.Progression.PalaceShardCount.Should().Be(profile.Progression.PalaceShardCount);
        before.Progression.PalaceRelationshipHistory!.Select(fact => fact.Choice).Should().Equal("help", "report");
        var payout = new { RunId = firstRun, PlayerId = profile.Id, Amount = 50 };
        await Deliver(firstRun, "ServantPalierPalaceShardsIntegrationEvent", payout);
        await Deliver(firstRun, "ServantPalierPalaceShardsIntegrationEvent", payout);

        var after = (await client.GetFromJsonAsync<PlayerProfileDto>(path))!;
        after.Progression.PalaceRelationshipHistory.Should().Equal(before.Progression.PalaceRelationshipHistory!);
        after.Progression.PalaceShardCount.Should().Be(before.Progression.PalaceShardCount + 50);
    }
}
