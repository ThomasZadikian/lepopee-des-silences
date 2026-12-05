using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.UnitTests.Common.Factories;

public static class TestGameEngineFactory
{
    public static MapNode CreateMapNode(
        NodeEventType eventType = NodeEventType.Combat,
        int riskLevel = 25,
        string rewardProfile = "standard",
        int row = 0,
        int lane = 0,
        IReadOnlyCollection<NodeId>? parentNodeIds = null,
        bool isBoss = false,
        NodeState initialState = NodeState.Available,
        Leds.GameEngine.Domain.Combats.RiskTier? combatRiskTier = null)
    {
        return MapNode.Create(
            eventType,
            riskLevel,
            rewardProfile,
            row,
            lane,
            parentNodeIds ?? Array.Empty<NodeId>(),
            isBoss,
            initialState,
            combatRiskTier);
    }

    public static void EnterNode(Run run, MapNode node) => run.SelectNode(node.Id.Value);

    public static Room CreateThresholdRoom(
        NodeEventType targetInitialEventType = NodeEventType.Combat,
        int depth = 0)
    {
        return CreateThresholdRoomWithTargetInitialNode(targetInitialEventType, depth).Room;
    }

    public static TestRoomWithTargetNode CreateThresholdRoomWithTargetInitialNode(
        NodeEventType targetInitialEventType,
        int depth = 0,
        Leds.GameEngine.Domain.Combats.RiskTier? targetCombatRiskTier = null)
    {
        var roomType = RoomType.Threshold;

        var bossProfile = RoomBossProfile.Create(
            bossId: "threshold-guardian",
            name: "Gardien du Seuil",
            roomType: roomType,
            dangerHint: "High",
            enemyTemplateKey: "boss-threshold-guardian-v1");

        var targetNode = CreateMapNode(
            eventType: targetInitialEventType,
            riskLevel: 25,
            rewardProfile: "standard",
            row: 0,
            lane: 1,
            isBoss: false,
            initialState: NodeState.Available,
            combatRiskTier: targetCombatRiskTier);

        var alternativeInitialNode = CreateMapNode(
            eventType: NodeEventType.Item,
            riskLevel: 10,
            rewardProfile: "standard",
            row: 0,
            lane: 0,
            initialState: NodeState.Available);

        var progressionNodeFromTarget = CreateMapNode(
            eventType: NodeEventType.Combat,
            riskLevel: 30,
            rewardProfile: "combat-common",
            row: 1,
            lane: 2,
            parentNodeIds: [targetNode.Id],
            initialState: NodeState.Available);

        var progressionNodeFromAlternativeA = CreateMapNode(
            eventType: NodeEventType.Rest,
            riskLevel: 5,
            rewardProfile: "healing-only",
            row: 1,
            lane: 1,
            parentNodeIds: [alternativeInitialNode.Id],
            initialState: NodeState.Available);

        var progressionNodeFromAlternativeB = CreateMapNode(
            eventType: NodeEventType.Rare,
            riskLevel: 40,
            rewardProfile: "rare",
            row: 2,
            lane: 0,
            parentNodeIds: [progressionNodeFromTarget.Id, progressionNodeFromAlternativeA.Id],
            initialState: NodeState.Available);

        var bossNode = CreateMapNode(
            eventType: NodeEventType.RoomBoss,
            riskLevel: 85,
            rewardProfile: "room-boss",
            row: 2,
            lane: 4,
            parentNodeIds: [progressionNodeFromTarget.Id, progressionNodeFromAlternativeA.Id],
            isBoss: true,
            initialState: NodeState.Available);

        var exitNode = CreateMapNode(NodeEventType.Exit, riskLevel: 0, rewardProfile: "exit",
            row: 3, lane: 2, parentNodeIds: [progressionNodeFromAlternativeB.Id, bossNode.Id]);
        var room = Room.Create(
            depth: depth,
            roomType: roomType,
            theme: "Threshold",
            bossProfile: bossProfile,
            nodes: new[]
            {
                targetNode,
                alternativeInitialNode,
                progressionNodeFromTarget,
                progressionNodeFromAlternativeA,
                progressionNodeFromAlternativeB,
                bossNode,
                exitNode
            });

        return new TestRoomWithTargetNode(room, targetNode);
    }

    public static Run CreateRun(
        NodeEventType targetInitialEventType = NodeEventType.Combat,
        bool lawDenialEnabled = false,
        int reputationGainBonusPercent = 0,
        bool himLitProtectionEnabled = false,
        bool caliceInfiniEnabled = false,
        RunMode mode = RunMode.Normal)
    {
        var room = CreateThresholdRoom(targetInitialEventType);

        return Run.StartNew(
            playerId: Guid.NewGuid(),
            seed: "seed-unit-test",
            generatorVersion: Room.InfiniteWayLayout,
            markovMatrixVersion: "markov-test",
            initialRoom: room,
            startedAt: DateTimeOffset.UtcNow,
            lawDenialEnabled: lawDenialEnabled,
            reputationGainBonusPercent: reputationGainBonusPercent,
            himLitProtectionEnabled: himLitProtectionEnabled,
            caliceInfiniEnabled: caliceInfiniEnabled,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create(),
            mode: mode);
    }

    public static Run CreateRunWithPlayerSnapshot(
        NodeEventType targetInitialEventType = NodeEventType.Combat)
    {
        var run = CreateRun(targetInitialEventType);

        var statBlock = RunCharacterStatSnapshot.Create(
            maxVitality: 100,
            attackPower: 12,
            defense: 6,
            startingGuard: 0,
            speed: 10,
            initiative: 10,
            focus: 0,
            mana: 0,
            charge: 0);

        var skills = new[]
        {
            RunCharacterSkillSnapshot.Create(
                skillDefinitionKey: "skill.basic.strike",
                displayName: "Frappe",
                skillType: "Damage",
                targetingMode: "SingleEnemy",
                effectType: "Damage",
                manaCost: 0,
                chargeCost: 0,
                basePower: 10,
                emotionalRegister: "Neutral")
        };

        var character = RunCharacterSnapshot.Create(
            characterId: Guid.NewGuid(),
            definitionKey: "character.player.self",
            displayName: "Le Porteur",
            statBlock: statBlock,
            skills: skills,
            emotionalRegisterCode: "Neutral");

        var snapshot = RunPlayerSnapshot.Create(
            playerId: run.PlayerId,
            displayName: "Joueur",
            characters: [character],
            createdAtUtc: DateTimeOffset.UtcNow);

        run.AttachPlayerSnapshot(snapshot);

        return run;
    }

    public static TestRunWithTargetNode CreateRunWithTargetInitialNode(
        NodeEventType targetInitialEventType)
    {
        var roomWithTargetNode = CreateThresholdRoomWithTargetInitialNode(
            targetInitialEventType);

        var run = Run.StartNew(
            playerId: Guid.NewGuid(),
            seed: "seed-unit-test-target-node",
            generatorVersion: Room.InfiniteWayLayout,
            markovMatrixVersion: "markov-test",
            initialRoom: roomWithTargetNode.Room,
            startedAt: DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());

        return new TestRunWithTargetNode(run, roomWithTargetNode.TargetNode);
    }

    public static TestRunWithTargetNode CreateRunWithSelectedTargetNode(
        NodeEventType targetInitialEventType)
    {
        var runWithTargetNode = CreateRunWithTargetInitialNode(
            targetInitialEventType);

        EnterNode(runWithTargetNode.Run, runWithTargetNode.TargetNode);

        return runWithTargetNode;
    }

    public static TestRunWithTargetNode CreateRunWithResolvedCurrentEvent(
        NodeEventType targetInitialEventType)
    {
        var runWithTargetNode = CreateRunWithSelectedTargetNode(
            targetInitialEventType);

        runWithTargetNode.Run.ResolveCurrentEvent();

        return runWithTargetNode;
    }

    public static Run CreateRunWithCompletedCurrentRoom()
    {
        var run = CreateRun();

        var bossNode = run.CurrentRoom.Nodes.Single(n => n.IsBoss);

        while (!run.CurrentRoom.AvailableNodes.Contains(bossNode))
            ResolveAndProgress(run, run.CurrentRoom.AvailableNodes.First());
        EnterNode(run, bossNode);
        run.ResolveCurrentEvent();

        return run;
    }

    public static Run.FloorEndModifierConsumptionResult ConfirmExitToNextRoom(Run run)
    {
        while (run.CurrentRoom.AvailableNodes.All(n => n.EventType != NodeEventType.Exit))
            ResolveAndProgress(run, run.CurrentRoom.AvailableNodes.First());
        var exitNode = run.CurrentRoom.AvailableNodes.Single(n => n.EventType == NodeEventType.Exit);
        var nextRoom = CreateThresholdRoom(depth: run.CurrentDepth + 1);
        return run.ConfirmRoomExit(exitNode.Id, nextRoom);
    }

    private static void ResolveAndProgress(Run run, MapNode node)
    {
        EnterNode(run, node);
        run.ResolveCurrentEvent();
        run.ProgressCurrentRoom();
    }
}

public sealed record TestRoomWithTargetNode(
    Room Room,
    MapNode TargetNode);

public sealed record TestRunWithTargetNode(
    Run Run,
    MapNode TargetNode);
