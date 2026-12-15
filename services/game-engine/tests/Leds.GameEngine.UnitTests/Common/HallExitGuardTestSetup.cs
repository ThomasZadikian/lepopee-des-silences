using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.UnitTests.Common;

public static class HallExitGuardTestSetup
{
    public static NodeId WalkToExit(Run run)
    {
        while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
        {
            run.SelectNode(run.CurrentRoom.AvailableNodes.First(n => n.EventType == NodeEventType.Combat).Id.Value);
            run.ResolveCurrentEvent();
            run.ProgressCurrentRoom();
        }
        return run.CurrentRoom.AvailableNodes.Single(n => n.EventType == NodeEventType.Exit).Id;
    }

    public static TacticalCombat StartGuard(Run run, NodeId node, string sourceKey = Run.HallExitGuardEnemyKey, bool allowFlee = false)
    {
        run.SelectHallExitGuard(node);
        var ally = Combatant.CreateAlly("hero", "Le Porteur", "Protagonist", 100);
        var enemy = Combatant.CreateEnemy(sourceKey, "Him’Lit", "Boss", 180);
        return TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoomId, node,
            [(ally, new SideBattlePosition(SideBattleRank.Front, 0))],
            [(enemy, new SideBattlePosition(SideBattleRank.Front, 0))],
            DateTime.UtcNow, canFlee: allowFlee, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
    }

    public static void DefeatGuardForTraversal(Run run, NodeId? node = null)
    {
        var battle = StartGuard(run, node ?? WalkToExit(run));
        run.StartTacticalCombat(battle);
        battle.Enemies.Single().ApplyDamage(int.MaxValue);
        battle.CompleteIfAllEnemiesDefeated();
        run.CompleteActiveCombat();
        run.ProgressCurrentRoom();
    }
}
