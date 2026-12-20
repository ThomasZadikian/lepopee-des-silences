using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using FluentAssertions;
using Leds.Player.Application.Players;
using Leds.Player.Application.Players.CreatePlayerProfile;
using Microsoft.AspNetCore.Hosting;

namespace Leds.Player.IntegrationTests.Controllers;

[Collection("PlayerApi")]
public sealed class SpendCurrencyOnceTests(PlayerApiFactory factory)
{
    [Fact]
    public async Task RepeatedConcurrentDebitsCommitOnlyOnceAndBindTheReceiptToOwnerAndAmount()
    {
        using var clientFactory = Configure(factory, out var key);
        using var client = CreateClient(clientFactory, key);
        var owner = await CreatePlayer(client);
        var other = await CreatePlayer(client);
        await Award(client, owner, 90);
        await Award(client, other, 50);
        var id = Guid.NewGuid();

        var attempts = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Spend(client, owner, id, 25)));

        attempts.Should().OnlyContain(result => result.Receipt == new Receipt(true, 65)
            && result.Status == HttpStatusCode.OK);
        await Award(client, owner, 10);
        (await Spend(client, owner, id, 25)).Should().Be((HttpStatusCode.OK, new Receipt(true, 65)));
        (await Spend(client, owner, id, 26)).Status.Should().Be(HttpStatusCode.Conflict);
        (await Spend(client, other, id, 25)).Status.Should().Be(HttpStatusCode.Conflict);
        (await ReadBalance(client, owner)).Should().Be(75);
        (await ReadBalance(client, other)).Should().Be(50);
    }

    [Fact]
    public async Task InsufficientFundsAreFinalForThatAttemptButANewPurchaseCanSpendLater()
    {
        using var clientFactory = Configure(factory, out var key);
        using var client = CreateClient(clientFactory, key);
        var owner = await CreatePlayer(client);
        var id = Guid.NewGuid();

        (await Spend(client, owner, id, 20)).Should().Be((HttpStatusCode.OK, new Receipt(false, 0)));
        await Award(client, owner, 35);

        (await Spend(client, owner, id, 20)).Should().Be((HttpStatusCode.OK, new Receipt(false, 0)));
        (await ReadBalance(client, owner)).Should().Be(35);
        (await Spend(client, owner, Guid.NewGuid(), 20)).Should().Be((HttpStatusCode.OK, new Receipt(true, 15)));
        (await ReadBalance(client, owner)).Should().Be(15);
    }

    [Fact]
    public async Task DifferentPurchaseIdsCannotBothSpendTheSameBalance()
    {
        using var clientFactory = Configure(factory, out var key);
        using var client = CreateClient(clientFactory, key);
        var owner = await CreatePlayer(client);
        await Award(client, owner, 30);

        var attempts = await Task.WhenAll(
            Spend(client, owner, Guid.NewGuid(), 20),
            Spend(client, owner, Guid.NewGuid(), 20));

        attempts.Should().BeEquivalentTo(
            new[] { (HttpStatusCode.OK, new Receipt(true, 10)), (HttpStatusCode.OK, new Receipt(false, 10)) });
        (await ReadBalance(client, owner)).Should().Be(10);
    }

    [Fact]
    public async Task CompetingLegacyAndProjectedCreditsAndBothDebitRoutesPreserveEveryWalletChange()
    {
        using var clientFactory = Configure(factory, out var key);
        using var client = CreateClient(clientFactory, key);
        var owner = await CreatePlayer(client);
        await Award(client, owner, 300);

        var changes = Enumerable.Range(0, 8).SelectMany(_ => new[]
        {
            Award(client, owner, 5),
            LegacyDebit(client, owner, 3),
            NewDebit(client, owner, 7),
            ProjectTreasure(client, owner),
        });
        await Task.WhenAll(changes);
        (await ReadBalance(client, owner)).Should().Be(380);
    }

    [Fact]
    public async Task DebitRequiresInternalAuthorizationValidArgumentsAndAnExistingAccount()
    {
        using var clientFactory = Configure(factory, out var key);
        using var unauthorized = clientFactory.CreateClient();
        using var client = CreateClient(clientFactory, key);
        var owner = await CreatePlayer(client);

        (await Spend(unauthorized, owner, Guid.NewGuid(), 1)).Status.Should().Be(HttpStatusCode.Unauthorized);
        (await Spend(client, owner, Guid.Empty, 1)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Spend(client, owner, Guid.NewGuid(), 0)).Status.Should().Be(HttpStatusCode.BadRequest);
        (await Spend(client, Guid.NewGuid(), Guid.NewGuid(), 1)).Status.Should().Be(HttpStatusCode.NotFound);
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Configure(
        PlayerApiFactory factory, out string key)
    {
        var internalKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        key = internalKey;
        return factory.WithWebHostBuilder(builder => builder.UseSetting("Authentication:InternalServiceKey", internalKey));
    }

    private static HttpClient CreateClient(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, string key)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Leds-Player-Service-Key", key);
        return client;
    }

    private static async Task<Guid> CreatePlayer(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v2/players", new { DisplayName = "Purchase debit test" });
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return (await response.Content.ReadFromJsonAsync<CreatePlayerProfileResponse>())!.Profile.Id;
    }

    private static async Task Award(HttpClient client, Guid owner, int amount)
    {
        using var response = await client.PostAsJsonAsync(InternalCurrency(owner, "award"), new { Amount = amount });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<(HttpStatusCode Status, Receipt? Receipt)> Spend(HttpClient client, Guid owner, Guid purchaseId, int amount)
    {
        using var response = await client.PostAsJsonAsync(InternalCurrency(owner, "spend-once"), new { purchaseId, amount });
        var receipt = response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<Receipt>() : null;
        return (response.StatusCode, receipt);
    }

    private static async Task LegacyDebit(HttpClient client, Guid owner, int amount)
    {
        using var response = await client.PostAsJsonAsync(InternalCurrency(owner, "spend"), new { Amount = amount });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        result.GetProperty("succeeded").GetBoolean().Should().BeTrue();
    }

    private static async Task NewDebit(HttpClient client, Guid owner, int amount)
        => (await Spend(client, owner, Guid.NewGuid(), amount)).Receipt!.Succeeded.Should().BeTrue();

    private static async Task ProjectTreasure(HttpClient client, Guid owner)
    {
        var nodeId = Guid.NewGuid();
        using var response = await client.PostAsJsonAsync("/api/v2/internal/projections/run-outcomes", new
        {
            EventId = nodeId,
            Type = "HallTreasurePalaceShardsIntegrationEvent",
            EventVersion = "v1",
            OccurredAtUtc = DateTime.UtcNow,
            PayloadJson = System.Text.Json.JsonSerializer.Serialize(new { NodeId = nodeId, PlayerId = owner, Amount = 15 }),
        });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task<int> ReadBalance(HttpClient client, Guid owner)
        => (await client.GetFromJsonAsync<PlayerProfileDto>($"/api/v2/players/{owner}"))!.Progression.PalaceShardCount;

    private static string InternalCurrency(Guid owner, string action) => $"/api/v2/internal/players/{owner}/currency/{action}";

    private sealed record Receipt(bool Succeeded, int RemainingBalance);
}
