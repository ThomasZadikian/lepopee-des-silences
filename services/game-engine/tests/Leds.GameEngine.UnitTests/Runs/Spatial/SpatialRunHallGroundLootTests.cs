using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialRunHallGroundLootTests
{
    private static readonly NodeId Site = new(Guid.Parse("7b8b5734-0868-4932-b3b2-e8768b8540ab"));
    private static readonly SpatialCell Anchor = new(4, 4);
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task Overflow_is_not_remote_collectible_and_swap_preserves_both_items_and_replays_once()
    {
        var f = new Fixture();
        var held = Assert.Single(f.Run.RunItems);
        var order = f.Order with { HeldItemId = held.Id.Value };
        f.Position = f.Position! with { StableCell = new(0, 0) };
        var view = Assert.IsType<SpatialHallGroundLootView>(await f.Service.ReadAsync(f.Scope, default));
        Assert.False(view.CanInteract);
        Assert.Equal(f.Drop.Id.Value, Assert.Single(view.Items).Id);
        Assert.Equal(SpatialHallGroundLootStatus.OutOfRange, (await f.Act(order)).Status);

        f.Position = f.Position with { StableCell = Anchor };
        Assert.Equal(SpatialHallGroundLootStatus.BagFull, (await f.Act(f.Order)).Status);
        Assert.Equal(SpatialHallGroundLootStatus.Applied, (await f.Act(order)).Status);
        f.Reload();
        Assert.Equal(1, f.Run.Revision);
        Assert.Equal(f.Drop.Id, Assert.Single(f.Run.RunItems).Id);
        Assert.Equal(held.Id.Value, Assert.Single((await f.Service.ReadAsync(f.Scope, default))!.Items).Id);
        Assert.Equal(SpatialHallGroundLootStatus.Replayed, (await f.Act(order)).Status);
        Assert.Equal(SpatialHallGroundLootStatus.DuplicatePayload,
            (await f.Act(order with { HeldItemId = Guid.NewGuid() })).Status);
        Assert.Equal(SpatialHallGroundLootStatus.StaleRun, (await f.Act(order with { RequestId = Guid.NewGuid() })).Status);
        Assert.Null(f.Run.CurrentRoom.CurrentNodeId);
        Assert.Equal(1, f.Run.Revision);
        f.Repository.Verify(r => r.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Pickup_uses_the_same_domain_inventory_capacity_and_never_advertises_unbound_drops()
    {
        var f = new Fixture(stackable: true);
        var decoy = Item("outside-the-pile");
        f.Run.DropCombatLootOnGround([decoy], new(RunItemOriginKind.Combat, "Hall", "Le Veilleur"));
        Assert.Equal(f.Drop.Id.Value, Assert.Single((await f.Service.ReadAsync(f.Scope, default))!.Items).Id);
        Assert.Equal(SpatialHallGroundLootStatus.ItemNotFound,
            (await f.Act(f.Order with { GroundItemId = decoy.Id.Value })).Status);
        Assert.Equal(SpatialHallGroundLootStatus.ReplacementUnavailable,
            (await f.Act(f.Order with { HeldItemId = Guid.NewGuid() })).Status);

        var held = Assert.Single(f.Run.RunItems);
        f.Run.UseItem(held.Id);
        Assert.Equal(1, held.Quantity);
        Assert.Equal(SpatialHallGroundLootStatus.Applied, (await f.Act(f.Order)).Status);
        Assert.Equal(held.Id, Assert.Single(f.Run.RunItems).Id);
        Assert.Equal(2, held.Quantity);
        Assert.Equal(decoy.Id, Assert.Single(f.Run.GroundItems).Id);
        Assert.Empty((await f.Service.ReadAsync(f.Scope, default))!.Items);
        Assert.Equal(SpatialHallGroundLootStatus.ItemNotFound,
            (await f.Act(f.Order with { ExpectedRunRevision = 1 })).Status);
    }

    [Fact]
    public async Task Wrong_owner_stale_position_obstacles_and_busy_states_never_mutate_the_run()
    {
        var f = new Fixture();
        Assert.Null(await f.Service.ReadAsync(f.Scope with { OwnerId = Guid.NewGuid() }, default));
        Assert.Equal(SpatialHallGroundLootStatus.NotFound,
            (await f.Service.ActAsync(f.Scope with { RoomId = Guid.NewGuid() }, f.Order, default)).Status);
        Assert.Equal(SpatialHallGroundLootStatus.BadRequest, (await f.Act(f.Order with { HeldItemId = f.Drop.Id.Value })).Status);
        Assert.Equal(SpatialHallGroundLootStatus.StaleMovement, (await f.Act(f.Order with { ExpectedMovementRevision = 1 })).Status);
        Assert.Equal(SpatialHallGroundLootStatus.StaleGeometry, (await f.Act(f.Order with { ExpectedGeometryRevision = 2 })).Status);
        var position = f.Position!;
        f.Position = position with { StableCell = new(4, 3), Walk = new(Guid.NewGuid(), Now, [new(4, 3), Anchor]) };
        Assert.Equal(SpatialHallGroundLootStatus.NotArrived, (await f.Act(f.Order)).Status);
        f.Position = position with { StableCell = new(2, 4) };
        f.Layout = f.Layout with { Grid = new(10, 10, [new(3, 4)]) };
        Assert.Equal(SpatialHallGroundLootStatus.Obscured, (await f.Act(f.Order)).Status);
        f.Run.SetPendingRewardOffer(RewardOfferId.New());
        Assert.Equal(SpatialHallGroundLootStatus.Busy, (await f.Act(f.Order)).Status);
        Assert.Equal(0, f.Run.Revision);
        Assert.True(f.Drop.IsOnGround);
        f.Repository.Verify(r => r.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task An_equipped_item_cannot_be_deposited_in_exchange_for_the_drop()
    {
        var f = new Fixture(equipped: true);
        var held = Assert.Single(f.Run.OwnedRunItems);
        Assert.Empty(f.Run.RunItems);
        var result = await f.Act(f.Order with { HeldItemId = held.Id.Value });
        Assert.Equal(SpatialHallGroundLootStatus.ReplacementUnavailable, result.Status);
        Assert.Equal(held.Id, Assert.Single(f.Run.OwnedRunItems).Id);
        Assert.Equal(f.Drop.Id, Assert.Single(f.Run.GroundItems).Id);
        f.Repository.Verify(r => r.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static RunItem Item(string key, int quantity = 1, int maxStack = 1) =>
        RunItem.Create(key, key, "B", RunItemType.Consumable, RunItemRarity.Common,
            quantity, RunItemEffectType.Heal, effectAmount: 12, isUsableOutsideCombat: true, maxStack: maxStack);

    private sealed class Fixture : ISpatialRunCombatTransaction, ISpatialHallPreviewLayout
    {
        public Run Run { get; private set; }
        public SpatialRunScope Scope { get; }
        public SpatialPreviewSession? Position { get; set; }
        public SpatialPreviewLayout Layout { get; set; } = new("test-layout", 1, .5, new(0, 0),
            new(10, 10, []), Watcher: new(Anchor, 1.25));
        public SpatialPreviewLayout Hall => Layout;
        public RunItem Drop { get; }
        public Mock<IRunRepository> Repository { get; } = new();
        public SpatialRunHallGroundLoot Service { get; }
        public SpatialHallGroundLootOrder Order => new(Guid.NewGuid(), 0, 0, 1, Drop.Id.Value);

        public Fixture(bool stackable = false, bool equipped = false)
        {
            var room = Room.Create(0, RoomType.Memory, "test", null,
                [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
            room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
            Run = Run.StartNew(Guid.NewGuid(), "ground-loot", Room.InfiniteWayLayout, "v1", room, Now, runItemCapacity: 1,
                explorationMode: ExplorationMode.Spatial, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            Scope = new(Run.PlayerId, Run.Id.Value, room.Id.Value);
            Position = new(Scope.OwnerId, Scope.RoomId, Layout.Key, 1, 0, 0, Anchor, null, []);
            var held = equipped
                ? RunItem.Create("held", "Talisman", "B", RunItemType.Equipment, RunItemRarity.Common,
                    1, RunItemEffectType.None, effectAmount: 0)
                : stackable ? Item("held", quantity: 2, maxStack: 2) : Item("held");
            Run.AddRunItem(held);
            Drop = stackable ? Item("held", maxStack: 2) : Item("reward");

            var ally = Combatant.CreateAlly("ally", "A", "A", 100);
            var enemy = Combatant.CreateEnemy("watcher", "Le Veilleur", "A", 50);
            var battle = TacticalCombat.Create(CombatId.New(), Run.Id, room.Id, Site,
                [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
                [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))], Now.UtcDateTime,
                emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
            Run.StartSpatialHallCombat(battle, Site);
            Run.RecordSpatialHallEngagement(Site, new(Guid.NewGuid(), 0, 0, 1, battle.Id));
            enemy.MarkDefeated();
            battle.CompleteIfAllEnemiesDefeated();
            Run.CompleteActiveCombat();
            var choice = RewardChoice.Create(RewardType.TemporaryItem, "A", "B", "reward");
            var offer = RewardOffer.Create(RewardSource.Combat, [choice]);
            Run.SetPendingRewardOffer(offer.Id);
            Run.BindSpatialHallReward(Site, battle.Id, offer.Id);
            var item = Run.ApplyReward(choice, Drop, respectBagCapacity: true);
            Assert.Equal(Drop.Id, item);
            Run.RecordSpatialHallRewardClaim(Site, offer.Id, Guid.NewGuid(), new string('A', 64), item);
            Run.ClearPendingRewardOffer();
            if (equipped)
            {
                var member = RunCharacterSnapshot.Create(Guid.NewGuid(), "character.player.self", "Porteur",
                    RunCharacterStatSnapshot.CreateDefault(), [], emotionalRegisterCode: "memoire",
                    equipmentLoadout: [new(held.Id.Value, null, held.DefinitionKey, "Neck")]);
                Run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(Run.PlayerId, "Équipe", [member], Now));
            }

            Repository.Setup(r => r.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()))
                .Callback<Run, CancellationToken>((run, _) => run.AcceptPersistedRevision(run.Revision + 1))
                .Returns(Task.CompletedTask);
            Service = new(this, this, Repository.Object, new FixedClock());
        }

        public void Reload() => Run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(Run));

        public Task<SpatialHallGroundLootResult> Act(SpatialHallGroundLootOrder order) =>
            Service.ActAsync(Scope, order, default);

        public async Task<T?> ExecuteAsync<T>(SpatialRunScope scope,
            Func<Run, SpatialPreviewSession?, CancellationToken, Task<T>> action, CancellationToken ct) where T : class =>
            scope == (Scope with { OrdinaryBattle = true }) ? await action(Run, Position, ct) : null;
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
