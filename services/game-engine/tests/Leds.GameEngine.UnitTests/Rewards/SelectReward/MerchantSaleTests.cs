using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Rewards.SelectReward;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Moq;

namespace Leds.GameEngine.UnitTests.Rewards.SelectReward;

public sealed class MerchantSaleTests
{
    [Fact]
    public async Task SaleConsumesOneUnitAndEnqueuesOneCredit()
    {
        var (run, item, offer, choice, handler, outbox) = Create();
        var request = new SelectRewardCommand(run.Id.Value, choice.Id.Value, run.PlayerId);
        var response = await handler.Handle(request, default);
        Assert.Equal(1, item.Quantity);
        Assert.False(run.HasPendingRewardOffer);
        Assert.True(response.RewardOffer.IsMerchant);
        await Assert.ThrowsAsync<DomainException>(() => handler.Handle(request, default));
        outbox.Verify(w => w.WriteAsync(new MerchantSalePalaceShardsIntegrationEvent(
            offer.Id.Value, run.Id.Value, run.PlayerId, 35), default), Times.Once);
    }

    [Fact]
    public async Task OtherPlayerCannotSell()
    {
        var (run, item, _, choice, handler, outbox) = Create();
        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(new SelectRewardCommand(run.Id.Value, choice.Id.Value, Guid.NewGuid()), default));
        Assert.Equal(2, item.Quantity);
        Assert.True(run.HasPendingRewardOffer);
        outbox.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SaleCannotCreditTestRuns()
    {
        var (run, item, _, choice, handler, outbox) = Create(RunMode.DeveloperSandbox);
        await Assert.ThrowsAsync<DomainException>(() =>
            handler.Handle(new SelectRewardCommand(run.Id.Value, choice.Id.Value, run.PlayerId), default));
        Assert.Equal(2, item.Quantity);
        outbox.VerifyNoOtherCalls();
    }

    [Fact]
    public void DoesNotResellImprovementMaterials()
    {
        var material = RunItem.Create(RunItem.PalaceForgeShardKey, "Forge", "", RunItemType.Consumable,
            RunItemRarity.Common, 2, RunItemEffectType.None, 0, lifecycle: "RuntimeRunOnly");
        Assert.Equal(0, MerchantTrade.SalePrice(material));
    }

    private static (Run, RunItem, RewardOffer, RewardChoice, SelectRewardCommandHandler, Mock<IOutboxWriter>) Create(
        RunMode mode = RunMode.Normal)
    {
        var run = TestGameEngineFactory.CreateRun(NodeEventType.Merchant, mode: mode);
        run.SelectNode(run.CurrentRoom.AvailableNodes.Single(node => node.EventType == NodeEventType.Merchant).Id.Value);
        run.ResolveCurrentEvent();
        var item = RunItem.Create("item.hall.butler-tea", "Reste de thé", "Rend des PV.", RunItemType.Consumable,
            RunItemRarity.Rare, 2, RunItemEffectType.Heal, 20, isUsableOutsideCombat: true, lifecycle: "RuntimeRunOnly");
        run.AddRunItem(item);

        var choice = RewardChoice.Create(RewardType.MerchantSale, item.DisplayName, item.Description,
            $"sell:{item.Id.Value:D}:Rare:35");
        var exit = RewardChoice.Create(RewardType.Decline, "Reprendre", "Aucun échange.", MerchantTrade.Exit);
        var offer = RewardOffer.Create(RewardSource.NodeEvent, [choice, exit]);
        run.SetPendingRewardOffer(offer.Id);
        var runs = new Mock<IRunRepository>();
        runs.Setup(r => r.GetByIdAsync(run.Id, default)).ReturnsAsync(run);
        var offers = new Mock<IRewardOfferRepository>();
        offers.Setup(r => r.GetByIdAsync(offer.Id, default)).ReturnsAsync(offer);
        var outbox = new Mock<IOutboxWriter>();
        return (run, item, offer, choice, new SelectRewardCommandHandler(runs.Object, offers.Object,
            Mock.Of<ICatalogContentGateway>(), Mock.Of<IPlayerProfileGateway>(), outbox.Object), outbox);
    }
}
