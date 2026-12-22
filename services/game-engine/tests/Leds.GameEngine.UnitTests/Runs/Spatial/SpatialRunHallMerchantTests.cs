using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Rewards;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.SharedBuildingBlocks.Errors;
using Leds.SharedBuildingBlocks.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialRunHallMerchantTests
{
    private static readonly SpatialCell Anchor = new(4, 4);
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Closed_hall_denies_new_orders_but_honours_a_pending_debit()
    {
        var f = new Fixture();
        Assert.Null(await f.Closed.ReadAsync(f.Scope, default));
        foreach (var order in new[] { f.Order(), f.Order("sell", Guid.NewGuid()) })
            Assert.Equal(SpatialHallMerchantStatus.NotFound, (await f.Closed.TradeAsync(f.Scope, order, default)).Status);
        Assert.Empty(f.Debits);
        Assert.Empty(f.Credits);

        f.LoseNextPlayerResponse = true;
        var pending = await f.Trade(f.Order());
        var attempt = pending.View!.PendingAttemptId!.Value;
        Assert.Equal(attempt, (await f.Closed.ReadAsync(f.Scope, default))!.PendingAttemptId);
        var recovered = await f.Closed.RecoverAsync(f.Scope, new(attempt), default);
        Assert.Equal(SpatialHallMerchantStatus.Purchased, recovered.Status);
        Assert.Single(f.Debits);
        Assert.Single(f.Run.RunItems);
        Assert.Null(await f.Closed.ReadAsync(f.Scope, default));
    }

    [Fact]
    public async Task Purchase_reserves_before_remote_debit_then_reloads_and_delivers_once_after_lost_response()
    {
        var f = new Fixture();
        var offer = await f.Read();
        Assert.Equal(350, offer!.Purchase!.Price);
        Assert.Equal("available", offer.State);
        var request = f.Order();
        f.LoseNextPlayerResponse = true;
        var pending = await f.Trade(request);
        Assert.Equal(SpatialHallMerchantStatus.Pending, pending.Status);
        Assert.Equal("pending", pending.View!.State);
        var attempt = pending.View.PendingAttemptId!.Value;
        Assert.NotEqual(request.RequestId, attempt);
        Assert.Single(f.Debits);
        Assert.Equal(0, f.Balance);
        Assert.Empty(f.Run.RunItems);
        Assert.Empty(f.Run.GroundItems);
        Assert.False(f.Run.IsAtSafePoint);
        Assert.True(f.Run.HasPendingRewardOffer);
        Assert.Throws<DomainException>(() => f.Run.Abandon(Now));
        Assert.Throws<DomainException>(() => f.Run.ClearPendingRewardOffer());

        f.Reload();
        var publicRun = Leds.GameEngine.Application.Runs.Dtos.RunDto.FromDomain(f.Run);
        Assert.Null(publicRun.PendingRewardOfferId);
        Assert.Equal(attempt, publicRun.SpatialMerchantAttemptId);
        var strictStore = Mock.Of<ISpatialRunHallStore>();
        var navigation = new SpatialRunHallNavigation(strictStore, f, Mock.Of<ISpatialRunPalierLayout>(), new FixedClock(), f);
        var reopened = await navigation.OpenAsync(f.Scope, default);
        Assert.Equal(SpatialPreviewStatus.Ok, reopened.Status);
        Assert.Equal(Anchor, reopened.View!.LastReachedCell);
        Assert.Equal(SpatialPreviewStatus.Ok, (await navigation.ReadAsync(f.Scope, default)).Status);
        Assert.Equal(SpatialPreviewStatus.Busy, (await navigation.MoveAsync(f.Scope,
            new(Guid.NewGuid(), f.Scope.RoomId, 0, 1, new SpatialCell(5, 4), null), default)).Status);
        f.Unpublish(); // Delivery is the frozen item, never a post-payment Catalogue dependency.
        Assert.Equal(attempt, (await f.Read())!.PendingAttemptId);
        Assert.Equal(SpatialHallMerchantStatus.Busy, (await f.Trade(f.Order())).Status);
        Assert.Equal(SpatialHallMerchantStatus.DuplicatePayload,
            (await f.Trade(request with { ExpectedRunRevision = 1 })).Status);
        Assert.Equal(SpatialHallMerchantStatus.NotFound, (await f.Recover(Guid.NewGuid())).Status);

        var recovered = await f.Recover(attempt);
        Assert.Equal(SpatialHallMerchantStatus.Purchased, recovered.Status);
        Assert.Equal("traded", recovered.View!.State);
        Assert.Equal("buy", recovered.View.LastTrade!.Action);
        Assert.Equal(350, recovered.View.LastTrade.Price);
        Assert.Equal("hall-tea-test", Assert.Single(f.Run.RunItems).DefinitionVersion);
        Assert.False(f.Run.HasPendingRewardOffer);
        Assert.Null(f.Run.CurrentRoom.CurrentNodeId);
        Assert.Equal(2, f.Run.Revision);
        Assert.Equal(2, f.PlayerCalls);
        Assert.Single(f.Debits);
        Assert.Equal(SpatialHallMerchantStatus.Replayed, (await f.Trade(request)).Status);
        Assert.Equal(SpatialHallMerchantStatus.Replayed, (await f.Recover(attempt)).Status);
        Assert.Equal(SpatialHallMerchantStatus.Traded, (await f.Trade(f.Order())).Status);
        Assert.Equal(2, f.PlayerCalls);
        Assert.Equal(2, f.Run.Revision);
    }

    [Fact]
    public async Task Insufficient_funds_do_not_consume_the_trade_but_the_same_attempt_keeps_its_refusal()
    {
        var f = new Fixture { Balance = 0 };
        var first = f.Order();
        var refused = await f.Trade(first);
        Assert.Equal(SpatialHallMerchantStatus.InsufficientFunds, refused.Status);
        Assert.Empty(f.Run.RunItems);
        Assert.Empty(f.Run.GroundItems);
        Assert.True(f.Run.IsAtSafePoint);
        Assert.False(f.Run.CurrentRoom.EntranceMerchantTraded);

        f.Reload();
        f.Balance = 350;
        Assert.Equal(SpatialHallMerchantStatus.InsufficientFunds, (await f.Trade(first)).Status);
        Assert.Equal(1, f.PlayerCalls);
        Assert.Equal(SpatialHallMerchantStatus.Purchased, (await f.Trade(f.Order())).Status);
        Assert.Equal(2, f.Debits.Count);
        Assert.Equal(0, f.Balance);
        Assert.Single(f.Run.RunItems);
    }

    [Fact]
    public async Task Sale_consumes_one_bag_item_and_stages_one_existing_credit_without_remote_debit()
    {
        var f = new Fixture();
        var item = Eligible("test.sale");
        f.Run.AddRunItem(item);
        var initial = await f.Read();
        var quote = Assert.Single(initial!.Sales);
        var order = f.Order("sell", item.Id.Value);
        Assert.Equal(MerchantTrade.SalePrice(item), quote.Price);
        Assert.Equal(SpatialHallMerchantStatus.Sold, (await f.Trade(order)).Status);
        f.Reload();
        Assert.Equal(SpatialHallMerchantStatus.Replayed, (await f.Trade(order)).Status);
        Assert.Equal(SpatialHallMerchantStatus.Traded, (await f.Trade(f.Order())).Status);
        Assert.Empty(f.Run.RunItems);
        Assert.Equal(0, f.PlayerCalls);
        Assert.Equal(1, f.Run.Revision);
        var credit = Assert.Single(f.Credits);
        Assert.NotEqual(order.RequestId, credit.OfferId);
        Assert.Equal(quote.Price, credit.Amount);
        Assert.Equal(f.Scope.OwnerId, credit.PlayerId);
    }

    [Fact]
    public async Task Bag_range_stationary_geometry_stock_and_scope_are_revalidated_without_making_an_intent()
    {
        var f = new Fixture();
        var order = f.Order();
        Assert.Null(await f.Service.ReadAsync(f.Scope with { OwnerId = Guid.NewGuid() }, default));
        Assert.Equal(SpatialHallMerchantStatus.NotFound,
            (await f.Service.TradeAsync(f.Scope with { RoomId = Guid.NewGuid() }, order, default)).Status);
        Assert.Equal(SpatialHallMerchantStatus.StaleRun, (await f.Trade(order with { ExpectedRunRevision = 2 })).Status);
        Assert.Equal(SpatialHallMerchantStatus.StaleMovement, (await f.Trade(order with { ExpectedMovementRevision = 2 })).Status);
        Assert.Equal(SpatialHallMerchantStatus.StaleGeometry, (await f.Trade(order with { ExpectedGeometryRevision = 2 })).Status);
        var original = f.Position;
        f.Position = original with { StableCell = new(0, 0) };
        Assert.False((await f.Read())!.CanInteract);
        Assert.Equal(SpatialHallMerchantStatus.OutOfRange, (await f.Trade(order)).Status);
        f.Position = original with { StableCell = new(4, 3), Walk = new(Guid.NewGuid(), Now, [new(4, 3), Anchor]) };
        Assert.Equal(SpatialHallMerchantStatus.NotArrived, (await f.Trade(order)).Status);
        f.Position = original with { StableCell = new(2, 4) };
        f.Profile = f.Profile with { Grid = new(10, 10, [new(3, 4)]) };
        Assert.Equal(SpatialHallMerchantStatus.Obscured, (await f.Trade(order)).Status);
        f.Position = original;

        f.Unpublish();
        Assert.Null((await f.Read())!.Purchase);
        Assert.Equal(SpatialHallMerchantStatus.NotOffered, (await f.Trade(order)).Status);
        f.Publish();
        f.Run.AddRunItem(Eligible("test.full"));
        Assert.Equal(SpatialHallMerchantStatus.BagFull, (await f.Trade(order)).Status);
        Assert.Equal(SpatialHallMerchantStatus.NotOffered, (await f.Trade(f.Order("sell", Guid.NewGuid()))).Status);
        Assert.Equal(0, f.Run.Revision);
        Assert.False(f.Run.HasPendingRewardOffer);
        Assert.Equal(0, f.PlayerCalls);
        Assert.Empty(f.Credits);
    }

    private static RunItem Eligible(string key) => RunItem.Create(key, "Test", "Test", RunItemType.Consumable, RunItemRarity.Common,
        1, RunItemEffectType.Heal, 10, lifecycle: "RuntimeRunOnly", isUsableOutsideCombat: true);

    private sealed class Fixture : ISpatialRunCombatTransaction, ISpatialHallPreviewLayout, ISpatialHallCurrencyDebit
    {
        private bool _inTransaction;
        public Run Run { get; private set; }
        public SpatialRunScope Scope { get; }
        public SpatialPreviewSession Position { get; set; }
        public SpatialPreviewLayout Profile { get; set; } = new("test", 1, .5, new(0, 0), new(10, 10, []),
            Merchant: new(Anchor, 1.25));
        public SpatialPreviewLayout Hall => Profile;
        public SpatialRunHallMerchant Closed { get; }
        public SpatialRunHallMerchant Service { get; }
        public Mock<ICatalogContentGateway> Catalog { get; } = new();
        public Dictionary<Guid, bool> Debits { get; } = [];
        public List<MerchantSalePalaceShardsIntegrationEvent> Credits { get; } = [];
        public int Balance { get; set; } = 350;
        public int PlayerCalls { get; private set; }
        public bool LoseNextPlayerResponse { get; set; }

        public Fixture()
        {
            var room = Room.Create(0, RoomType.Memory, "test", null,
                [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
            room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
            Run = Run.StartNew(Guid.NewGuid(), "comptoir", Room.InfiniteWayLayout, "v1", room, Now, runItemCapacity: 1,
                explorationMode: ExplorationMode.Spatial, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            Scope = new(Run.PlayerId, Run.Id.Value, Run.CurrentRoomId.Value);
            Position = new(Scope.OwnerId, Scope.RoomId, Profile.Key, 1, 0, 0, Anchor, null, []);
            Publish();
            var runs = new Mock<IRunRepository>();
            runs.Setup(repo => repo.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()))
                .Callback<Run, CancellationToken>((run, _) => Save(run)).Returns(Task.CompletedTask);
            runs.Setup(repo => repo.UpdateWithRewardAsync(It.IsAny<Run>(), It.IsAny<RewardOffer>(), It.IsAny<CancellationToken>()))
                .Callback<Run, RewardOffer, CancellationToken>((run, offer, _) =>
                {
                    Assert.Equal(run.PendingRewardOfferId, offer.Id);
                    Assert.Equal(RewardSource.EntranceMerchant, offer.Source);
                    Save(run);
                }).Returns(Task.CompletedTask);
            var events = new Mock<IOutboxWriter>();
            events.Setup(writer => writer.WriteAsync(It.IsAny<MerchantSalePalaceShardsIntegrationEvent>(), It.IsAny<CancellationToken>()))
                .Callback<MerchantSalePalaceShardsIntegrationEvent, CancellationToken>((credit, _) => Credits.Add(credit))
                .Returns(Task.CompletedTask);
            Closed = new(this, this, runs.Object, events.Object, Catalog.Object, this, new FixedClock(),
                NullLogger<SpatialRunHallMerchant>.Instance);
            Service = new(this, this, runs.Object, events.Object, Catalog.Object, this, new FixedClock(),
                NullLogger<SpatialRunHallMerchant>.Instance, counterOpen: true);
        }

        public void Publish() => Catalog.Setup(c => c.GetItemDefinitionByKeyAsync(HallMerchantStock.ItemKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Success(new(HallMerchantStock.ItemKey, "hall-tea-test",
                "Reste de thé", "Description", null, "Consumable", "Tea", "Rare", "Both", "RuntimeRunOnly", "Additive", 20,
                true, true, EffectValue: 35, EffectRunType: "HealAndManaRestorePercent")));

        public void Unpublish() => Catalog.Setup(c => c.GetItemDefinitionByKeyAsync(HallMerchantStock.ItemKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<CatalogItemDefinitionSnapshot>.Failure(Error.Create("no_tea", "Unavailable")));

        private void Save(Run run)
        {
            Assert.True(_inTransaction);
            run.AcceptPersistedRevision(run.Revision + 1);
            Reload();
        }

        public void Reload() => Run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(Run));

        public Task<SpatialHallMerchantView?> Read() => Service.ReadAsync(Scope, default);
        public SpatialHallMerchantOrder Order(string action = "buy", Guid? item = null) =>
            new(Guid.NewGuid(), Run.Revision, Position.MovementRevision, Position.GeometryRevision, action, item);
        public Task<SpatialHallMerchantResult> Trade(SpatialHallMerchantOrder order) => Service.TradeAsync(Scope, order, default);
        public Task<SpatialHallMerchantResult> Recover(Guid attempt) => Service.RecoverAsync(Scope, new(attempt), default);

        public async Task<T?> ExecuteAsync<T>(SpatialRunScope scope, Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action,
            CancellationToken ct) where T : class
        {
            if (scope != Scope) return null;
            Assert.False(_inTransaction);
            _inTransaction = true;
            try { return await action(Run, Position, ct); }
            finally { _inTransaction = false; }
        }

        public Task<bool> TrySpendOnceAsync(Guid playerId, Guid attempt, int amount, CancellationToken ct)
        {
            Assert.False(_inTransaction);
            Assert.Equal(Scope.OwnerId, playerId);
            Assert.Equal(Run.GetSpatialMerchantIntent()!.AttemptId, attempt);
            Assert.Equal(350, amount);
            ++PlayerCalls;
            if (!Debits.TryGetValue(attempt, out var paid))
            {
                paid = Balance >= amount;
                if (paid) Balance -= amount;
                Debits.Add(attempt, paid);
            }
            if (LoseNextPlayerResponse)
            {
                LoseNextPlayerResponse = false;
                throw new HttpRequestException("Response lost after durable debit.");
            }
            return Task.FromResult(paid);
        }
    }

    private sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
}
