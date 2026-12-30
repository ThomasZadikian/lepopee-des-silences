using FluentAssertions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats;

public sealed class CombatItemHelperTests
{
    [Fact]
    public void GetUsableBattleItems_ShouldReturnBattleItems_WhenRunHasUsableBattleItems()
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var battleItem = RunItem.Create(
            "item.consumable.minor-heal",
            "Baume de mémoire",
            "Restores vitality",
            RunItemType.Consumable,
            RunItemRarity.Common,
            quantity: 2,
            RunItemEffectType.Heal,
            effectAmount: 15);
        run.AddRunItem(battleItem);

        var result = CombatItemHelper.GetUsableBattleItems(run);

        result.Should().HaveCount(1);
        result.Single().DefinitionKey.Should().Be("item.consumable.minor-heal");
        result.Single().EffectType.Should().Be("Heal");
        result.Single().EffectAmount.Should().Be(15);
        result.Single().Quantity.Should().Be(2);
        result.Single().TargetingType.Should().Be("SingleAlly");
    }

    [Theory]
    [InlineData(RunItemType.Consumable, RunItemEffectType.Guard, true, true)]
    [InlineData(RunItemType.Consumable, RunItemEffectType.None, true, false)]
    [InlineData(RunItemType.Consumable, RunItemEffectType.Heal, false, false)]
    [InlineData(RunItemType.Equipment, RunItemEffectType.Heal, true, false)]
    public void GetUsableBattleItems_RequiresACombatEffectAnEligibleItemTypeAndCatalogPermission(
        RunItemType type, RunItemEffectType effect, bool combatAllowed, bool expected)
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var item = RunItem.Create("item.example", "Objet", "Test", type, RunItemRarity.Common,
            1, effect, 8, isUsableInCombat: combatAllowed);
        run.AddRunItem(item);

        CombatItemHelper.GetUsableBattleItems(run).Should().HaveCount(expected ? 1 : 0);
    }

    [Fact]
    public void GetUsableBattleItems_ShouldNotReturnConsumedItems()
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var item = RunItem.Create(
            "item.consumable.minor-heal",
            "Baume de mémoire",
            "Restores vitality",
            RunItemType.Consumable,
            RunItemRarity.Common,
            quantity: 1,
            RunItemEffectType.Heal,
            effectAmount: 15);
        run.AddRunItem(item);
        item.ConsumeOne();

        var result = CombatItemHelper.GetUsableBattleItems(run);

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetUsableBattleItems_ShouldReturnEmpty_WhenRunHasNoItems()
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;

        var result = CombatItemHelper.GetUsableBattleItems(run);

        result.Should().BeEmpty();
    }

    [Fact]
    public void GetUsableBattleItems_ShouldReturnMultipleItems_WhenRunHasMultipleBattleItems()
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var item1 = RunItem.Create(
            "item.consumable.minor-heal",
            "Baume de mémoire",
            "Restores vitality",
            RunItemType.Consumable,
            RunItemRarity.Common,
            quantity: 2,
            RunItemEffectType.Heal,
            effectAmount: 15);
        var item2 = RunItem.Create(
            "item.consumable.mana-potion",
            "Potion de mana",
            "Restores mana",
            RunItemType.Consumable,
            RunItemRarity.Uncommon,
            quantity: 1,
            RunItemEffectType.ManaRestore,
            effectAmount: 5);
        run.AddRunItem(item1);
        run.AddRunItem(item2);

        var result = CombatItemHelper.GetUsableBattleItems(run);

        result.Should().HaveCount(2);
    }

    [Fact]
    public void GetUsableBattleItems_ShouldFilterMixedItemsCorrectly()
    {
        var run = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var battleItem = RunItem.Create(
            "item.battle",
            "Battle Item",
            "Heals in battle",
            RunItemType.Consumable,
            RunItemRarity.Common,
            quantity: 1,
            RunItemEffectType.Heal,
            effectAmount: 10);
        var nonBattleItem = RunItem.Create(
            "item.non-battle", "Thé d’exploration", "Heals only outside combat",
            RunItemType.Consumable, RunItemRarity.Common, 1, RunItemEffectType.Heal, 10,
            isUsableInCombat: false);
        run.AddRunItem(battleItem);
        run.AddRunItem(nonBattleItem);

        var result = CombatItemHelper.GetUsableBattleItems(run);

        result.Should().HaveCount(1);
        result.Single().DefinitionKey.Should().Be("item.battle");
    }
    [Fact]
    public void BattleBagContainsCombatOnlyAndDualUseButNotGroundOrExplorationOnlyItems()
    {
        var run=TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat).Run;
        var mushroom=LuminescentMushroom.Create();
        var herb=RunItem.Create("item.dual","Herbe","Test",RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.Heal,20,isUsableInCombat:true,isUsableOutsideCombat:true);
        var key=FolieFinds.CreateKey();
        var field=RunItem.Create("item.field-only","Objet de terrain","Test",RunItemType.Consumable,RunItemRarity.Common,
            1,RunItemEffectType.Heal,10,isUsableInCombat:false,isUsableOutsideCombat:true);
        var ground=RunItem.Create("item.on-ground","Objet au sol","Test",RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.Heal,10);
        foreach(var item in new[]{mushroom,herb,key,field,ground})run.AddRunItem(item);
        ground.PlaceOnGround(run.CurrentRoom.Id.Value);
        CombatItemHelper.GetUsableBattleItems(run).Select(i=>i.DefinitionKey).Should().BeEquivalentTo([mushroom.DefinitionKey,herb.DefinitionKey]);
    }
}
