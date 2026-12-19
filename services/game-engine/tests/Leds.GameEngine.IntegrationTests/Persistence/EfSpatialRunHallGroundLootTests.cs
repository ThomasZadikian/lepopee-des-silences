using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfSpatialRunHallGroundLootTests(GameEnginePostgresFixture fixture)
{
    private static readonly NodeId Site = new(Guid.Parse("7b8b5734-0868-4932-b3b2-e8768b8540ab"));
    private static readonly SpatialCell Anchor = new(4, 4);

    [Fact]
    public async Task Concurrent_exact_swap_changes_the_bag_once_and_reopens_a_recoverable_deposit()
    {
        var (owner, connectionString) = fixture.CreateContext();
        using var setup = owner;
        var runs = new EfRunRepository(owner);
        var (run, original, overflow) = FullRunWithGroundReward();
        await runs.AddAsync(run, default);
        var scope = new SpatialRunScope(run.PlayerId, run.Id.Value, run.CurrentRoomId.Value);
        var layouts = new TestLayout();
        var position = new SpatialPreviewSession(scope.OwnerId, scope.RoomId, layouts.Hall.Key, 1, 0, 0, Anchor, null, []);
        Assert.True(await new EfSpatialRunHallStore(owner).For(scope).TryCreateAsync(position, default));

        using var other = fixture.CreateContext(connectionString);
        var otherRuns = new EfRunRepository(other);
        var serviceA = new SpatialRunHallGroundLoot(new EfSpatialRunCombatTransaction(owner, runs), layouts, runs, TimeProvider.System);
        var serviceB = new SpatialRunHallGroundLoot(new EfSpatialRunCombatTransaction(other, otherRuns), layouts, otherRuns, TimeProvider.System);
        var order = new SpatialHallGroundLootOrder(Guid.NewGuid(), 0, 0, 1, overflow.Id.Value, original.Id.Value);
        var results = await Task.WhenAll(serviceA.ActAsync(scope, order, default), serviceB.ActAsync(scope, order, default));
        Assert.Single(results, result => result.Status == SpatialHallGroundLootStatus.Applied);
        Assert.Single(results, result => result.Status == SpatialHallGroundLootStatus.Replayed);

        using var reopen = fixture.CreateContext(connectionString);
        var reopener = new EfRunRepository(reopen);
        var service = new SpatialRunHallGroundLoot(new EfSpatialRunCombatTransaction(reopen, reopener),
            layouts, reopener, TimeProvider.System);
        var reading = Assert.IsType<SpatialHallGroundLootView>(await service.ReadAsync(scope, default));
        Assert.True(reading.CanInteract);
        Assert.Equal(1, reading.RunRevision);
        Assert.Equal(original.Id.Value, Assert.Single(reading.Items).Id);
        Assert.Null(await service.ReadAsync(scope with { OwnerId = Guid.NewGuid() }, default));
        var stored = await reopener.GetByIdAsync(run.Id, default);
        Assert.Equal(overflow.Id, Assert.Single(stored!.RunItems).Id);
        Assert.Null(stored.CurrentRoom.CurrentNodeId);
        Assert.False(await reopen.OutboxMessages.AnyAsync());
        Assert.False(await reopen.RewardOffers.AnyAsync());
        Assert.Equal(0, await reopen.SpatialRunHallSessions.Select(state => state.StorageRevision).SingleAsync());
    }

    private static (Run Run, RunItem Held, RunItem Drop) FullRunWithGroundReward()
    {
        var room = Room.Create(0, RoomType.Memory, "test", null,
            [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var matrix = Common.TestEmotionalAffinityMatrix.Create();
        var run = Run.StartNew(Guid.NewGuid(), "ground-loot", Room.InfiniteWayLayout, "v1", room, DateTimeOffset.UtcNow,
            runItemCapacity: 1, explorationMode: ExplorationMode.Spatial, emotionalAffinityMatrix: matrix);
        var held = Item("held");
        var loot = Item("loot");
        run.AddRunItem(held);

        var ally = Combatant.CreateAlly("ally", "A", "A", 100);
        var enemy = Combatant.CreateEnemy("watcher", "Le Veilleur", "A", 50);
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, Site,
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
            [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))], DateTime.UtcNow, emotionalAffinityMatrix: matrix);
        run.StartSpatialHallCombat(battle, Site);
        run.RecordSpatialHallEngagement(Site, new(Guid.NewGuid(), 0, 0, 1, battle.Id));
        enemy.MarkDefeated();
        battle.CompleteIfAllEnemiesDefeated();
        run.CompleteActiveCombat();
        var choice = RewardChoice.Create(RewardType.TemporaryItem, "A", "B", "loot");
        var offer = RewardOffer.Create(RewardSource.Combat, [choice]);
        run.SetPendingRewardOffer(offer.Id);
        run.BindSpatialHallReward(Site, battle.Id, offer.Id);
        var ground = run.ApplyReward(choice, loot, respectBagCapacity: true);
        Assert.Equal(loot.Id, ground);
        run.RecordSpatialHallRewardClaim(Site, offer.Id, Guid.NewGuid(), new string('A', 64), ground);
        run.ClearPendingRewardOffer();
        return (run, held, loot);
    }

    private static RunItem Item(string key) => RunItem.Create(key, key, "Test", RunItemType.Consumable, RunItemRarity.Common,
        quantity: 1, RunItemEffectType.Heal, effectAmount: 12, maxStack: 1);

    private sealed class TestLayout : ISpatialHallPreviewLayout
    {
        public SpatialPreviewLayout Hall { get; } = new("test-layout", 1, .5, new(0, 0), new(10, 10, []),
            Watcher: new(Anchor, 1.25));
    }
}
