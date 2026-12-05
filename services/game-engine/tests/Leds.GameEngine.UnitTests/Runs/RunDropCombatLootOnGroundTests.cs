using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RunDropCombatLootOnGroundTests
{
    private static RunItem CreateItem(string key) => RunItem.Create(
        key, "Baume de mémoire", "Restaure une partie de la vitalité.",
        RunItemType.Consumable, RunItemRarity.Common, quantity: 1,
        RunItemEffectType.Heal, effectAmount: 25);

    [Fact]
    public void DropCombatLootOnGround_ShouldCollectWhenTheInventoryHasCapacity()
    {
        var run = TestGameEngineFactory.CreateRun();
        var item = CreateItem("item.heal");

        run.DropCombatLootOnGround([item]);

        run.RunItems.Should().Contain(item);
        item.IsOnGround.Should().BeFalse();
        run.GroundItems.Should().BeEmpty();
    }

    [Fact]
    public void DropCombatLootOnGround_ShouldExposeOverflowInTheRoomAndAllowAnExchange()
    {
        var run = TestGameEngineFactory.CreateRun();
        for (var index = 0; index < run.RunItemCapacity; index++)
            run.AddRunItem(CreateItem($"item.held.{index}"));
        var held = run.RunItems.First();
        var loot = CreateItem("item.overflow");

        run.DropCombatLootOnGround([loot]);

        loot.GroundRoomId.Should().Be(run.CurrentRoom.Id.Value);
        RunDto.FromDomain(run).CurrentRoom.GroundItems.Should().ContainSingle()
            .Which.Id.Should().Be(loot.Id.Value);

        run.SwapGroundItemIntoInventory(loot.Id, held.Id);

        run.RunItems.Should().HaveCount(run.RunItemCapacity).And.Contain(loot);
        run.GroundItems.Should().ContainSingle().Which.Should().Be(held);
    }

    [Fact]
    public void DropCombatLootOnGround_ShouldDoNothing_WhenThereAreNoItems()
    {
        var run = TestGameEngineFactory.CreateRun();
        var itemCountBefore = run.RunItems.Count;

        run.DropCombatLootOnGround([]);

        run.RunItems.Count.Should().Be(itemCountBefore);
    }
}
