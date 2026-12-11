using FluentAssertions;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RunDevorationTransitionTests
{
    [Fact]
    public void DevorationChargesOnlyForThePassedRoomWhenLeavingItWithoutCombat()
    {
        var entry = RoomWithExit(0);
        var run = Run.StartNew(Guid.NewGuid(), "devoration-test", "test", "test", entry,
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        var startingHp = run.CurrentHp;
        LeaveWithoutCombat(run, 1);
        run.CurrentHp.Should().Be(startingHp);

        run.PromulgateLaw(PalaceLaw.Create("law.devoration", "Dévoration", "1",
            [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.RoomTraversalHpDrain, 1, RunModifierDuration.UntilRoomEnds)]));
        run.CurrentHp.Should().Be(startingHp, "entering a room under Dévoration does not tax the previous room");

        LeaveWithoutCombat(run, 2);

        run.CurrentHp.Should().BeLessThan(startingHp);
        run.GetActiveModifiers(RunModifierType.RoomTraversalHpDrain).Should().BeEmpty();
    }

    private static void LeaveWithoutCombat(Run run, int nextDepth)
    {
        run.SelectNode(run.CurrentRoom.AvailableNodes.Single().Id.Value);
        run.ResolveCurrentEvent();
        run.ProgressCurrentRoom();
        run.ConfirmRoomExit(run.CurrentRoom.AvailableNodes.Single().Id, RoomWithExit(nextDepth),
            applyRoomTraversalDrain: true);
    }

    private static Room RoomWithExit(int depth)
    {
        var item = TestGameEngineFactory.CreateMapNode(eventType: NodeEventType.Item);
        var exit = TestGameEngineFactory.CreateMapNode(eventType: NodeEventType.Exit, row: 1,
            parentNodeIds: [item.Id]);
        return Room.Create(depth, RoomType.Threshold, "Threshold", bossProfile: null, [item, exit]);
    }
}
