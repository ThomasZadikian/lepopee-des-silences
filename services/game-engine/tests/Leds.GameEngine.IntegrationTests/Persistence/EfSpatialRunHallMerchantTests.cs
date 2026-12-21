using System.Net;
using System.Net.Http.Json;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Rewards;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Catalog;
using Leds.GameEngine.Infrastructure.Persistence.Outbox;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialRunHallMerchantTests(GameEnginePostgresFixture fixture)
{
    private static readonly SpatialCell Anchor = new(4, 4);

    [Fact]
    public async Task Concurrent_exact_buy_reserves_first_locks_movement_and_delivers_one_unit()
    {
        var (owner, connectionString) = fixture.CreateContext();
        using var setup = owner;
        var runs = new EfRunRepository(owner);
        var room = Room.Create(0, RoomType.Memory, "test", null,
            [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var run = Run.StartNew(Guid.NewGuid(), "merchant", Room.InfiniteWayLayout, "v1", room, DateTimeOffset.UtcNow,
            explorationMode: ExplorationMode.Spatial, emotionalAffinityMatrix: Common.TestEmotionalAffinityMatrix.Create());
        await runs.AddAsync(run, default);
        var scope = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var layouts = new TestLayouts();
        var position = new SpatialPreviewSession(scope.OwnerId, scope.RoomId, layouts.Hall.Key, 1, 0, 0, Anchor, null, []);
        Assert.True(await new EfSpatialRunHallStore(owner).For(scope).TryCreateAsync(position, default));

        using var other = fixture.CreateContext(connectionString);
        using var observer = fixture.CreateContext(connectionString);
        using var http = new HttpClient(new FakeCatalog()) { BaseAddress = new Uri("https://catalog.internal") };
        var catalog = new HttpCatalogContentGateway(http);
        var wallet = new PausedWallet();
        var serviceA = Service(owner);
        var serviceB = Service(other);
        var readOnly = Service(observer);
        var order = new SpatialHallMerchantOrder(Guid.NewGuid(), 0, 0, 1, "buy");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var a = serviceA.TradeAsync(scope, order, timeout.Token);
        try
        {
            await wallet.FirstCall.Task.WaitAsync(timeout.Token);
            var durable = (await new EfRunRepository(observer).GetByIdAsync(run.Id, timeout.Token))!;
            var attempt = Assert.IsType<SpatialMerchantIntent>(durable.GetSpatialMerchantIntent());
            Assert.Equal(1, durable.Revision);
            Assert.Equal(attempt.AttemptId, await observer.RewardOffers.Select(offer => offer.Id).SingleAsync(timeout.Token));
            Assert.Empty(durable.GroundItems);
            Assert.Empty(durable.RunItems);
            var wire = RunDto.FromDomain(durable);
            Assert.Null(wire.PendingRewardOfferId);
            Assert.Equal(attempt.AttemptId, wire.SpatialMerchantAttemptId);
            Assert.False(await new EfSpatialRunHallStore(observer).IsAvailableAsync(scope, timeout.Token));
            var navigation = new SpatialRunHallNavigation(new EfSpatialRunHallStore(observer), layouts, layouts, TimeProvider.System,
                new EfSpatialRunCombatTransaction(observer, new EfRunRepository(observer)));
            Assert.Equal(SpatialPreviewStatus.Ok, (await navigation.OpenAsync(scope, timeout.Token)).Status);
            Assert.Equal(SpatialPreviewStatus.Busy, (await navigation.MoveAsync(scope,
                new(Guid.NewGuid(), scope.RoomId, 0, 1, new SpatialCell(5, 4), null), timeout.Token)).Status);
            Assert.Equal(SpatialHallMerchantStatus.Busy,
                (await readOnly.TradeAsync(scope, order with { RequestId = Guid.NewGuid(), ExpectedRunRevision = 1 }, timeout.Token)).Status);
            var b = serviceB.TradeAsync(scope, order, timeout.Token);
            await wallet.SecondCall.Task.WaitAsync(timeout.Token);
            wallet.AllowDecision.TrySetResult();
            var settled = await Task.WhenAll(a, b);
            Assert.Single(settled, result => result.Status == SpatialHallMerchantStatus.Purchased);
            Assert.All(settled, result => Assert.Contains(result.Status,
                new[] { SpatialHallMerchantStatus.Purchased, SpatialHallMerchantStatus.Replayed, SpatialHallMerchantStatus.Pending }));
            Assert.Equal(1, wallet.Debits);
            Assert.Equal(SpatialHallMerchantStatus.Replayed, (await readOnly.RecoverAsync(scope, new(attempt.AttemptId), timeout.Token)).Status);
        }
        finally
        {
            wallet.AllowDecision.TrySetResult();
        }
        using var reopened = fixture.CreateContext(connectionString);
        var actual = (await new EfRunRepository(reopened).GetByIdAsync(run.Id, timeout.Token))!;
        var tea = Assert.Single(actual.RunItems);
        Assert.Equal(HallMerchantStock.ItemKey, tea.DefinitionKey);
        Assert.Equal(1, tea.Quantity);
        Assert.Equal(2, actual.Revision);
        Assert.False(actual.HasPendingRewardOffer);
        Assert.True(actual.CurrentRoom.EntranceMerchantTraded);
        Assert.Empty(await reopened.RewardOffers.ToListAsync(timeout.Token));
        Assert.Empty(await reopened.OutboxMessages.ToListAsync(timeout.Token));

        SpatialRunHallMerchant Service(Leds.GameEngine.Infrastructure.Persistence.GameEngineDbContext db)
        {
            var repository = new EfRunRepository(db);
            return new(new EfSpatialRunCombatTransaction(db, repository), layouts, repository, new EfOutboxWriter(db),
                catalog, wallet, TimeProvider.System, NullLogger<SpatialRunHallMerchant>.Instance, counterOpen: true);
        }
    }

    private sealed class TestLayouts : ISpatialHallPreviewLayout, ISpatialRunPalierLayout
    {
        public SpatialPreviewLayout Hall { get; } = new("test", 1, .5, new(0, 0), new(10, 10, []), Merchant: new(Anchor, 1.25));
        public SpatialPreviewLayout Palier => Hall;
    }

    private sealed class FakeCatalog : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var tea = new CatalogItemDefinitionSnapshot(HallMerchantStock.ItemKey, "test", "Reste de thé", "Description", null,
                "Consumable", "Tea", "Rare", "Both", "RuntimeRunOnly", "Additive", 20, true, true,
                EffectValue: 35, EffectRunType: "HealAndManaRestorePercent");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { definition = tea }) });
        }
    }

    private sealed class PausedWallet : ISpatialHallCurrencyDebit
    {
        public TaskCompletionSource FirstCall { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource SecondCall { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource AllowDecision { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly System.Collections.Concurrent.ConcurrentDictionary<Guid, bool> _attempts = new();
        private int _calls;
        public int Debits => _attempts.Count;
        public async Task<bool> TrySpendOnceAsync(Guid playerId, Guid purchaseId, int amount, CancellationToken ct)
        {
            Assert.Equal(350, amount);
            if (Interlocked.Increment(ref _calls) == 1) FirstCall.TrySetResult();
            else SecondCall.TrySetResult();
            await AllowDecision.Task.WaitAsync(ct);
            return _attempts.GetOrAdd(purchaseId, true);
        }
    }
}
