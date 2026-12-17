using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Runs.EntranceMerchant;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class HallMerchantStockEndpointTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task HallMerchant_WithLegacyCatalogAndNoTea_SellsNoHistoricalItem()
    {
        factory.ResetDatabase();
        using var hall = CreateHallFactory();
        using var client = CreatePlayerClient(hall);
        var started = await StartHallAsync(client);

        using var opened = await client.PostAsync(
            $"/api/v2/runs/{started.Run.Id}/rooms/{started.Run.CurrentRoom.Id}/entrance-merchant", null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK, because: await opened.Content.ReadAsStringAsync());
        var dto = (await opened.Content.ReadFromJsonAsync<OpenEntranceMerchantResponse>())!.RewardOffer;
        dto.Choices.Should().ContainSingle().Which.PayloadKey.Should().Be(MerchantTrade.Exit);
    }

    [Fact]
    public async Task HallMerchant_PreviouslySavedOffer_HidesAndRejectsLegacyPurchaseWithoutLockingExit()
    {
        factory.ResetDatabase();
        using var hall = CreateHallFactory();
        using var client = CreatePlayerClient(hall);
        var started = await StartHallAsync(client);
        var path = $"/api/v2/runs/{started.Run.Id}/rewards";
        var legacyChoice = RewardChoice.Create(RewardType.TemporaryItem, "Baume de mémoire", "Ancien article",
            "item:item.consumable.minor-heal:Baume de mémoire:Ancien article:Consumable:Common:Heal:15",
            palaceShardCost: 10);
        var leave = RewardChoice.Create(RewardType.Decline, "Quitter", "Sans transaction", MerchantTrade.Exit);
        var staleOffer = RewardOffer.Create(RewardSource.EntranceMerchant, [legacyChoice, leave]);
        using (var scope = hall.Services.CreateScope())
        {
            var runs = scope.ServiceProvider.GetRequiredService<IRunRepository>();
            var run = await runs.GetByIdAsync(new RunId(started.Run.Id), CancellationToken.None);
            run!.OpenEntranceMerchant(staleOffer.Id);
            await runs.UpdateWithRewardAsync(run, staleOffer, CancellationToken.None);
        }

        using var pending = await client.GetAsync($"{path}/pending");
        pending.StatusCode.Should().Be(HttpStatusCode.OK, because: await pending.Content.ReadAsStringAsync());
        var dto = await pending.Content.ReadFromJsonAsync<RewardOfferDto>();
        dto!.Choices.Should().ContainSingle().Which.Id.Should().Be(leave.Id.Value);

        using var buy = await client.PostAsJsonAsync($"{path}/select", new { ChoiceId = legacyChoice.Id.Value });
        buy.StatusCode.Should().Be(HttpStatusCode.Conflict, because: await buy.Content.ReadAsStringAsync());

        using var exit = await client.PostAsJsonAsync($"{path}/select", new { ChoiceId = leave.Id.Value });
        exit.StatusCode.Should().Be(HttpStatusCode.OK, because: await exit.Content.ReadAsStringAsync());
        using var reopened = await client.PostAsync(
            $"/api/v2/runs/{started.Run.Id}/rooms/{started.Run.CurrentRoom.Id}/entrance-merchant", null);
        reopened.StatusCode.Should().Be(HttpStatusCode.OK, because: await reopened.Content.ReadAsStringAsync());
    }

    private WebApplicationFactory<Program> CreateHallFactory() =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICatalogContentGateway>();
            services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
            {
                RoomDefinitions = [new CatalogRoomDefinition(Room.HallCatalogKey, "Hall", "", null,
                    "Palais intérieur", "Common", "Welcome", 0, int.MaxValue, 1, null, null, null,
                    null, null, false, "palais", true, false, [])],
                WorldDefinitions = [new CatalogWorldDefinition("palais", "Palais", Room.HallCatalogKey)]
            });
        }));

    private static HttpClient CreatePlayerClient(
        WebApplicationFactory<Program> hall)
    {
        var client = hall.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        return client;
    }

    private static async Task<StartRunResponse> StartHallAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v2/runs", new { PlayerId = GameEngineApiFactory.TestPlayerId });
        response.StatusCode.Should().Be(HttpStatusCode.Created, because: await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<StartRunResponse>())!;
    }
}
