using System.Reflection;
using FluentAssertions;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RunDeepBranchCoverageTests
{
    [Fact]
    public void StartTacticalCombat_ShouldCoverEveryGuardAndSuccessPath()
    {
        var run = TestGameEngineFactory.CreateRun();
        var nodeId = run.CurrentRoom.Nodes.First().Id;
        Assert.Throws<DomainException>(() => run.StartTacticalCombat(
            CreateCombat(run, nodeId, new RunId(Guid.NewGuid()))));

        var inactiveCombat = CreateCombat(run, nodeId);
        SetProperty(inactiveCombat, nameof(TacticalCombat.Status), CombatStatus.Completed);
        Assert.Throws<DomainException>(() => run.StartTacticalCombat(inactiveCombat));

        var inactiveRun = TestGameEngineFactory.CreateRun();
        SetProperty(inactiveRun, nameof(Run.Status), RunStatus.Resolved);
        Assert.Throws<DomainException>(() => inactiveRun.StartTacticalCombat(
            CreateCombat(inactiveRun, inactiveRun.CurrentRoom.Nodes.First().Id)));

        var mismatchedActiveIdRun = TestGameEngineFactory.CreateRun();
        SetProperty(mismatchedActiveIdRun, nameof(Run.ActiveCombatId), CombatId.New());
        Assert.Throws<DomainException>(() => mismatchedActiveIdRun.StartTacticalCombat(
            CreateCombat(mismatchedActiveIdRun, mismatchedActiveIdRun.CurrentRoom.Nodes.First().Id)));

        var active = CreateCombat(run, nodeId);
        run.StartTacticalCombat(active);
        run.RequireActiveTacticalCombat().Should().BeSameAs(active);
        Assert.Throws<DomainException>(() => run.StartTacticalCombat(CreateCombat(run, nodeId)));
    }

    [Fact]
    public void CompleteActiveCombatById_ShouldCoverMissingMismatchAndSuccessPaths()
    {
        var emptyRun = TestGameEngineFactory.CreateRun();
        Assert.Throws<DomainException>(() => emptyRun.RequireActiveTacticalCombat());
        Assert.Throws<DomainException>(() => emptyRun.CompleteActiveCombat(CombatId.New()));

        var fixture = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat);
        var combat = CreateCombat(fixture.Run, fixture.TargetNode.Id);
        fixture.Run.StartTacticalCombat(combat);
        Assert.Throws<DomainException>(() => fixture.Run.CompleteActiveCombat(CombatId.New()));
        fixture.Run.PlayerState.GainGuard(24);
        fixture.Run.CompleteActiveCombat(combat.Id);
        fixture.Run.PlayerState.Guard.Should().Be(0);
        fixture.Run.HasActiveCombat.Should().BeFalse();
        fixture.TargetNode.State.Should().Be(NodeState.Resolved);
    }

    [Fact]
    public void EscapeActiveCombat_ShouldCoverMissingNotEscapedAndEscapedPaths()
    {
        var noCombat = TestGameEngineFactory.CreateRun();
        Assert.Throws<DomainException>(() => noCombat.EscapeActiveCombat());

        var fixture = TestGameEngineFactory.CreateRunWithSelectedTargetNode(NodeEventType.Combat);
        var combat = CreateCombat(fixture.Run, fixture.TargetNode.Id, canFlee: true);
        fixture.Run.StartTacticalCombat(combat);
        Assert.Throws<DomainException>(() => fixture.Run.EscapeActiveCombat());
        SetProperty(combat, nameof(TacticalCombat.Status), CombatStatus.Escaped);
        fixture.Run.PlayerState.GainGuard(24);
        fixture.Run.EscapeActiveCombat();
        fixture.Run.PlayerState.Guard.Should().Be(0);
        fixture.Run.HasActiveCombat.Should().BeFalse();
        fixture.TargetNode.State.Should().Be(NodeState.Resolved);
    }

    [Fact]
    public void SwapGroundItemIntoInventory_ShouldCoverValidationAndSuccessfulModifierTransfer()
    {
        var run = TestGameEngineFactory.CreateRun();
        var held = Item("item.held", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        var otherHeld = Item("item.other-held", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        var ground = Item("item.ground", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        var otherGround = Item("item.other-ground", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        run.AddRunItem(held);
        run.AddRunItem(otherHeld);
        for (var index = 2; index < run.RunItemCapacity; index++)
            run.AddRunItem(Item($"item.capacity.{index}", RunItemType.Consumable, RunItemEffectType.Heal, 1));
        run.DropCombatLootOnGround([ground, otherGround]);

        Assert.Throws<DomainException>(() => run.SwapGroundItemIntoInventory(ground.Id, ground.Id));
        Assert.Throws<DomainException>(() => run.SwapGroundItemIntoInventory(new RunItemId(Guid.NewGuid()), held.Id));
        Assert.Throws<DomainException>(() => run.SwapGroundItemIntoInventory(ground.Id, new RunItemId(Guid.NewGuid())));
        Assert.Throws<DomainException>(() => run.SwapGroundItemIntoInventory(held.Id, otherHeld.Id));
        Assert.Throws<DomainException>(() => run.SwapGroundItemIntoInventory(ground.Id, otherGround.Id));

        var grant = RunModifier.Create(RunModifierType.AttackPowerBonus, 1,
            RunModifierDuration.UntilRoomEnds, "RunItem", held.DefinitionKey);
        run.AddRunModifier(grant);
        run.SwapGroundItemIntoInventory(ground.Id, held.Id);
        ground.IsOnGround.Should().BeFalse();
        held.IsOnGround.Should().BeTrue();
        grant.IsConsumed.Should().BeTrue();
    }

    [Fact]
    public void TryCollectGroundItem_ShouldCoverStackCapacityAndFreshPickupBranches()
    {
        var run = TestGameEngineFactory.CreateRun();
        var stack = Item("item.stack", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        run.AddRunItem(stack);
        var merge = Item("item.stack", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        merge.PlaceOnGround(run.CurrentRoom.Id.Value);
        AddPersistedItem(run, merge);
        InvokeTryCollect(run, merge).Should().BeTrue();

        var fullRun = TestGameEngineFactory.CreateRun();
        for (var index = 0; index < fullRun.RunItemCapacity; index++)
            fullRun.AddRunItem(Item($"item.capacity.{index}", RunItemType.Consumable, RunItemEffectType.Heal, 1));
        var blocked = Item("item.blocked", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        blocked.PlaceOnGround(fullRun.CurrentRoom.Id.Value);
        AddPersistedItem(fullRun, blocked);
        InvokeTryCollect(fullRun, blocked).Should().BeFalse();

        var freshRun = TestGameEngineFactory.CreateRun();
        var fresh = Item("item.fresh", RunItemType.Consumable, RunItemEffectType.Heal, 1);
        fresh.PlaceOnGround(freshRun.CurrentRoom.Id.Value);
        AddPersistedItem(freshRun, fresh);
        InvokeTryCollect(freshRun, fresh).Should().BeTrue();
        fresh.IsOnGround.Should().BeFalse();
    }

    [Fact]
    public void DebugClearActiveCurse_ShouldConsumeOnlyActiveCurseModifiers()
    {
        var run = TestGameEngineFactory.CreateRun();
        var activeCurse = RunModifier.Create(RunModifierType.AttackPowerBonus, 1,
            RunModifierDuration.UntilRoomEnds, "Curse", "curse.active");
        var consumedCurse = RunModifier.Create(RunModifierType.AttackPowerBonus, 1,
            RunModifierDuration.UntilRoomEnds, "Curse", "curse.consumed");
        consumedCurse.Consume(DateTime.UtcNow.AddMinutes(-1));
        var law = RunModifier.Create(RunModifierType.AttackPowerBonus, 1,
            RunModifierDuration.UntilRoomEnds, "PalaceLaw", "law.active");
        run.AddRunModifier(activeCurse);
        run.AddRunModifier(consumedCurse);
        run.AddRunModifier(law);
        run.DebugClearActiveCurse();
        activeCurse.IsConsumed.Should().BeTrue();
        law.IsConsumed.Should().BeFalse();
    }

    private static RunItem Item(string key, RunItemType type, RunItemEffectType effectType, int quantity) =>
        RunItem.Create(key, key, "Test", type, default, quantity, effectType, 10);

    private static TacticalCombat CreateCombat(
        Run run, NodeId nodeId, RunId? runId = null, bool canFlee = false)
    {
        var ally = Combatant.CreateAlly("player.self", "Porteur", "Porteur", 100);
        var enemy = Combatant.CreateEnemy("enemy.test", "Écho", "Bruiser", 50);
        return TacticalCombat.Create(CombatId.New(), runId ?? run.Id, run.CurrentRoom.Id, nodeId,
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
            [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))],
            DateTime.UtcNow, canFlee: canFlee,
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
    }

    private static bool InvokeTryCollect(Run run, RunItem item)
    {
        var method = typeof(Run).GetMethod("TryCollectGroundItem", BindingFlags.NonPublic | BindingFlags.Instance)!;
        return (bool)method.Invoke(run, [item])!;
    }

    private static void AddPersistedItem(Run run, RunItem item)
    {
        var field = typeof(Run).GetField("_runItems", BindingFlags.NonPublic | BindingFlags.Instance)!;
        ((List<RunItem>)field.GetValue(run)!).Add(item);
    }

    private static void SetPrivate(object instance, string fieldName, object? value) =>
        instance.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(instance, value);

    private static void SetProperty(object instance, string propertyName, object? value) =>
        instance.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!
            .SetValue(instance, value);
}
