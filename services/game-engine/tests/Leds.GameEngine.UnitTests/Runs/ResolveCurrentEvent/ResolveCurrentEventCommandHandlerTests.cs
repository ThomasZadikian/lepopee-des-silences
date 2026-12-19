using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Ports;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Contracts;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Application.Events.Ports;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.ProgressRun;
using Leds.GameEngine.Application.Runs.ResolveCurrentEvent;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Results;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.ResolveCurrentEvent;

public sealed class ResolveCurrentEventCommandHandlerTests
{
    private static ITacticalEnemyTurnDriver CreateTacticalEnemyTurnDriver()
    {
        var driver = new Mock<ITacticalEnemyTurnDriver>();
        driver
            .Setup(service => service.PlayWhileEnemyHasInitiative(
                It.IsAny<Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat>()))
            .Returns(new TacticalEnemyTurnsResult([], []));
        return driver.Object;
    }

    private static Mock<INodeEventResolverDispatcher> CreateDispatcherMock(
        NodeEventResolutionKind resolutionKind = NodeEventResolutionKind.NarrativeFragmentRevealed)
    {
        var dispatcher = new Mock<INodeEventResolverDispatcher>();

        dispatcher
            .Setup(service => service.Resolve(It.IsAny<NodeEventResolutionContext>()))
            .Returns(NodeEventResolutionResult.Create(
                resolutionKind,
                "Test outcome",
                "Test outcome description",
                narrativeFragments: new[]
                {
                    new NarrativeFragmentDto(
                        "Elise",
                        "Test narrative fragment.")
                }));

        return dispatcher;
    }

    private static Mock<IEventContentResolver> CreateContentResolverMock()
    {
        return new Mock<IEventContentResolver>();
    }

    private static Mock<ICatalogContentGateway> CreateCatalogGatewayMock()
    {
        return new Mock<ICatalogContentGateway>();
    }

    private static Mock<ICombatEncounterDraftGenerator> CreateEncounterDraftGeneratorMock()
    {
        return new Mock<ICombatEncounterDraftGenerator>();
    }

    private static ResolveCurrentEventCommandHandler CreateHandler(
        Mock<IRunRepository> repository,
        Mock<INodeEventResolverDispatcher> dispatcher,
        Mock<ICombatFactory>? combatFactory = null)
    {
        return new ResolveCurrentEventCommandHandler(
            repository.Object,
            dispatcher.Object,
            CreateContentResolverMock().Object,
            CreateCatalogGatewayMock().Object,
            CreateEncounterDraftGeneratorMock().Object,
            combatFactory?.Object ?? new Mock<ICombatFactory>().Object,
            new TacticalCombatFactory(),
            CreateTacticalEnemyTurnDriver(),
            new Mock<IRewardOfferRepository>().Object,
            new RewardOfferFactory(new Mock<Leds.GameEngine.Application.Combats.ICombatRiskProfileResolver>().Object, Mock.Of<ICatalogContentGateway>(), new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>())),
            Mock.Of<IClock>());
    }

    [Fact]
    public async Task CrackedTrayRecordsDeferredBenefitsThroughNativeResolveChoiceAndProgress()
    {
        var node = MapNode.Create(NodeEventType.Memory, 0, HallCrackedTray.NodeKey, 0, 0, []);
        var next = MapNode.Create(NodeEventType.Combat, 0, "combat-common", 1, 0, [node.Id]);
        var exit = MapNode.Create(NodeEventType.Exit, 0, "exit", 2, 0, [next.Id]);
        var room = Room.Create(0, RoomType.Threshold, "Threshold", null, [node, next, exit]);
        var run = Run.StartNew(Guid.NewGuid(), "tray", Room.InfiniteWayLayout, "matrix-v1", room,
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: Common.TestEmotionalAffinityMatrix.Create());
        run.SelectNode(node.Id.Value);

        var repository = new Mock<IRunRepository>();
        repository.Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None)).ReturnsAsync(run);
        var dispatcher = new Mock<INodeEventResolverDispatcher>(MockBehavior.Strict);
        var resolve = CreateHandler(repository, dispatcher);
        var progress = new ProgressRunCommandHandler(repository.Object, new CurrentEventChoiceRequirementResolver([]));
        var choose = new ChooseCurrentEventOptionCommandHandler(repository.Object,
            Mock.Of<ICurrentEventChoiceResolverDispatcher>(MockBehavior.Strict), Mock.Of<ICatalogContentGateway>(MockBehavior.Strict));

        var opened = await resolve.Handle(new ResolveCurrentEventCommand(run.Id.Value), CancellationToken.None);
        opened.Outcome.RequiresPlayerChoice.Should().BeTrue();
        opened.Run.HallCrackedTrayOutcome!.Choices.Should().HaveCount(4);
        opened.Run.ActiveCombatId.Should().BeNull();
        opened.Run.PendingRewardOfferId.Should().BeNull();

        var advance = () => progress.Handle(new ProgressRunCommand(run.Id.Value), CancellationToken.None);
        await advance.Should().ThrowAsync<Leds.GameEngine.Domain.Common.DomainException>()
            .WithMessage("*requires a player choice*");

        var answered = await choose.Handle(new ChooseCurrentEventOptionCommand(run.Id.Value, "help"), CancellationToken.None);
        answered.Result.Accepted.Should().BeTrue();
        answered.Run.HallCrackedTrayOutcome!.RequiresPlayerChoice.Should().BeFalse();
        RunDto.FromDomain(run).HallCrackedTrayOutcome!.NarrativeFragments.Should().Equal(answered.Result.NarrativeFragments);
        answered.Run.InventoryItems.Should().BeEmpty();
        answered.Run.PendingRewardOfferId.Should().BeNull();
        run.MemoryFragments.Should().ContainSingle(marker => marker == HallCrackedTrayEffects.Help);
        answered.Run.HallCrackedTrayBenefits.Should().Be(
            new HallCrackedTrayBenefitsDto(50, 2, ButlerProtectionPending: false, EscortFavorPending: false));
        var repeat = () => choose.Handle(new ChooseCurrentEventOptionCommand(run.Id.Value, "help"), CancellationToken.None);
        await repeat.Should().ThrowAsync<Leds.GameEngine.Domain.Common.DomainException>()
            .WithMessage("*already been resolved*");
        run.MemoryFragments.Should().ContainSingle(marker => marker == HallCrackedTrayEffects.Help);

        var continued = await advance();
        continued.Run.HallCrackedTrayOutcome.Should().BeNull();
        continued.Run.CurrentRoom.AvailableNodes.Should().ContainSingle(candidate => candidate.Id == next.Id.Value);
    }

    [Fact]
    public async Task Handle_ShouldResolveCurrentEvent_AndKeepRunActive_WhenRoomBossIsNotResolved()
    {
        var run = TestGameEngineFactory.CreateRun();
        var selectedNode = run.CurrentRoom.AvailableNodes.First();

        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var dispatcher = CreateDispatcherMock();

        var handler = CreateHandler(repository, dispatcher);

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.Run.Id.Should().Be(run.Id.Value);
        response.Run.Status.Should().Be(RunStatus.Active.ToString());
        response.Run.CurrentRoom.State.Should().Be(RoomState.NodeResolved.ToString());

        var resolvedNode = response.Run.CurrentRoom.Nodes
            .Single(node => node.Id == selectedNode.Id.Value);

        resolvedNode.State.Should().Be(NodeState.Resolved.ToString());

        repository.Verify(
            repo => repo.UpdateAsync(run, CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task Rest_RecoversLivingPartyOnceWithoutRevivingOrOpeningLoot()
    {
        var run = Run.StartNew(Guid.NewGuid(), "rest-test", Room.InfiniteWayLayout, "test",
            TestGameEngineFactory.CreateThresholdRoom(NodeEventType.Rest), DateTimeOffset.UtcNow,
            maxHp: 100, currentHp: 100, mana: 40, maxMana: 40,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
        TestGameEngineFactory.EnterNode(run, run.CurrentRoom.AvailableNodes.Single(node => node.EventType == NodeEventType.Rest));
        var stats = RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 40, 0);
        RunCharacterSnapshot Member(string key) =>
            RunCharacterSnapshot.Create(Guid.NewGuid(), key, key, stats, [], emotionalRegisterCode: "Neutral");
        var porteur = Member("character.player.self");
        var mina = Member("character.mina");
        var thomas = Member("character.thomas");
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur",
            [porteur, mina, thomas], DateTimeOffset.UtcNow));
        var maxHp = run.PlayerState.MaxVitality;
        var maxMana = run.PlayerState.MaxMana;
        run.ApplyVitalityLoss(maxHp / 2);
        run.PlayerState.SpendMana(maxMana / 2);
        var beforeHp = run.PlayerState.CurrentVitality;
        var beforeMana = run.PlayerState.Mana;
        mina.UpdateCurrentResources(97, 2);
        thomas.UpdateCurrentResources(0, 2);

        var repository = new Mock<IRunRepository>();
        repository.Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None)).ReturnsAsync(run);
        var handler = CreateHandler(repository, CreateDispatcherMock(NodeEventResolutionKind.RestResolved));
        var request = new ResolveCurrentEventCommand(run.Id.Value);

        var response = await handler.Handle(request, CancellationToken.None);

        response.Outcome.ResolutionKind.Should().Be("RestResolved");
        response.Run.CurrentRoom.State.Should().Be(RoomState.NodeResolved.ToString());
        run.PendingRewardOfferId.Should().BeNull();
        run.CurrentHp.Should().Be(beforeHp + (int)Math.Round(maxHp * 0.25));
        run.PlayerState.Mana.Should().Be(beforeMana + (int)Math.Round(maxMana * 0.25));
        mina.CurrentVitality.Should().Be(100);
        mina.CurrentMana.Should().Be(12);
        thomas.CurrentVitality.Should().Be(0);
        thomas.CurrentMana.Should().Be(2);

        await FluentActions.Awaiting(() => handler.Handle(request, CancellationToken.None))
            .Should().ThrowAsync<Leds.GameEngine.Domain.Common.DomainException>();
        run.CurrentHp.Should().Be(beforeHp + (int)Math.Round(maxHp * 0.25));
        mina.CurrentMana.Should().Be(12);
        repository.Verify(repo => repo.UpdateAsync(run, CancellationToken.None), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldThrowNotFoundException_WhenRunDoesNotExist()
    {
        var runId = Guid.NewGuid();

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(new RunId(runId), CancellationToken.None))
            .ReturnsAsync((Run?)null);

        var dispatcher = CreateDispatcherMock();

        var handler = CreateHandler(repository, dispatcher);

        var act = () => handler.Handle(
            new ResolveCurrentEventCommand(runId),
            CancellationToken.None);

        await act.Should()
            .ThrowAsync<NotFoundException>()
            .WithMessage($"Run with id '{runId}' was not found.");
    }

    [Fact]
    public async Task Handle_ShouldThrowDomainException_WhenNoNodeWasSelected()
    {
        var run = TestGameEngineFactory.CreateRun();

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var dispatcher = CreateDispatcherMock();

        var handler = CreateHandler(repository, dispatcher);

        var act = () => handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        await act.Should()
            .ThrowAsync<Leds.GameEngine.Domain.Common.DomainException>()
            .WithMessage("No node has been selected for the current room depth.");
    }

    [Fact]
    public async Task ResolveCurrentEvent_ShouldFail_WhenSelectedNodeAlreadyResolved()
    {
        // The node is already Resolved — no Selected node exists at current depth.
        var runWithNode = TestGameEngineFactory.CreateRunWithResolvedCurrentEvent(NodeEventType.Item);
        var run = runWithNode.Run;

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var handler = CreateHandler(repository, CreateDispatcherMock());

        var act = () => handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        await act.Should()
            .ThrowAsync<Leds.GameEngine.Domain.Common.DomainException>()
            .WithMessage("No node has been selected for the current room depth.");
    }

    [Fact]
    public async Task ResolveCurrentEvent_ShouldNotModifyRoomMapTopology()
    {
        var run = TestGameEngineFactory.CreateRun();
        var nodeCountBefore = run.CurrentRoom.Nodes.Count;
        var selectedNode = run.CurrentRoom.AvailableNodes.First();
        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var handler = CreateHandler(repository, CreateDispatcherMock());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.Run.CurrentRoom.Nodes.Should().HaveCount(nodeCountBefore,
            because: "ResolveCurrentEvent must not add or remove nodes from the RoomMap.");
    }

    [Fact]
    public async Task ResolveCurrentEvent_ShouldKeepRunProgressionConsistent()
    {
        var run = TestGameEngineFactory.CreateRun();
        var selectedNode = run.CurrentRoom.AvailableNodes.First();
        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var handler = CreateHandler(repository, CreateDispatcherMock());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        // Run remains Active (boss not yet reached).
        response.Run.Status.Should().Be(RunStatus.Active.ToString());

        // Room transitioned to NodeResolved — ready for progress.
        response.Run.CurrentRoom.State.Should().Be(RoomState.NodeResolved.ToString());

        // The selected node is on the entry row.
        response.Run.CurrentRoom.CurrentNodeDepth.Should().Be(0);

        // The target node is now Resolved.
        response.Run.CurrentRoom.Nodes
            .Single(n => n.Id == selectedNode.Id.Value)
            .State.Should().Be(NodeState.Resolved.ToString());

        // Repository was updated exactly once.
        repository.Verify(
            repo => repo.UpdateAsync(run, CancellationToken.None),
            Times.Once);

        // Outcome carries the correct node metadata.
        response.Outcome.NodeId.Should().Be(selectedNode.Id.Value);
        response.Outcome.Title.Should().NotBeNullOrWhiteSpace();
        response.Outcome.Description.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(false, RunMode.Normal, 0, 1)]
    [InlineData(true, RunMode.Normal, 0, 1)]
    [InlineData(true, RunMode.Normal, 3, 4)]
    [InlineData(true, RunMode.Normal, 6, 7)]
    [InlineData(true, RunMode.DeveloperSandbox, 6, 1)]
    public async Task Handle_ShouldIncludeEncounterDraft_ForCombatEvent(
        bool hasCatalogBinding, RunMode mode, int companionTalentPoints, int expectedReferenceLevel)
    {
        Run run;
        MapNode selectedNode;
        if (hasCatalogBinding)
        {
            selectedNode = TestGameEngineFactory.CreateMapNode(row: 0, lane: 1);
            var room = Room.Create(0, RoomType.Memory, "Welcome",
                null, [selectedNode]);
            room.AttachCatalogBinding(new CatalogRoomBinding(
                "room.halldentree", "Hall", null, null, null, null, null, false));
            run = Run.StartNew(Guid.NewGuid(), "infinite-way-seed", "gen-test", "markov-test",
                room, DateTimeOffset.UtcNow, mode: mode,
                emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
            run.SelectNode(selectedNode.Id.Value);
        }
        else
        {
            run = TestGameEngineFactory.CreateRun(NodeEventType.Combat);
            selectedNode = run.CurrentRoom.AvailableNodes.First();
            TestGameEngineFactory.EnterNode(run, selectedNode);
        }

        var stats = RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 50, 0);
        RunCharacterSnapshot Member(string key, string name) =>
            RunCharacterSnapshot.Create(Guid.NewGuid(), key, name, stats, [], emotionalRegisterCode: "Neutral");
        var porteur = Member("character.player.self", "Le Porteur");
        var mina = Member("character.mina", "Mina");
        var thomas = Member("character.thomas", "Thomas");
        var mane = Member("character.mane", "Mané");
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur",
            [porteur, mina, thomas, mane], DateTimeOffset.UtcNow));
        var tree = HeroTalentTrees.For(mane.DefinitionKey)!;
        var keys = tree.Branches[0].Talents.Take(companionTalentPoints).Select(node => node.Key);
        mane.ReplaceTalentKeys(tree.ValidateSelection(
            (companionTalentPoints == 6 ? keys.Append(tree.Capstone!.Key) : keys).ToArray()));

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var dispatcher = CreateDispatcherMock(NodeEventResolutionKind.CombatStarted);

        var contentResolver = new Mock<IEventContentResolver>();
        contentResolver
            .Setup(r => r.ResolveAsync(It.IsAny<EventContentResolutionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ResolvedNodeEventContent>.Success(
                new ResolvedCombatEventContent(
                    EventTemplateKey: "event-combat-shadow-v1",
                    EventTemplateVersion: "1.0.0",
                    Tags: new[] { "combat" },
                    EnemyTemplateKey: "enemy-shadow-v1",
                    EnemyTemplateVersion: "1.0.0",
                    RiskLevel: selectedNode.RiskLevel)));

        var catalogGateway = new Mock<ICatalogContentGateway>();

        catalogGateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([
                new CatalogSkillDefinition("skill.basic.strike", "Frappe", "Inflige un coup de mêlée.",
                    "Damage", "SingleEnemy", "Damage", 0, 0, 8, [], "Neutral")
            ]);
        var draftEnemy = new CatalogEnemyDefinition(
            "enemy.threshold.doubt-fragment", "Fragment de Doute", "", "Fragile",
            new[] { "Threshold" }, 1, 1, 2, new[] { "fragile" }, new[] { "skill.basic.strike" },
            Menace: 1);

        catalogGateway
            .Setup(g => g.ListCompatibleEnemyDefinitionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { draftEnemy });

        var draftGenerator = new Mock<ICombatEncounterDraftGenerator>();
        var expectedDraft = new CombatEncounterDraft(
            run.Id.Value, run.CurrentRoom.Id.Value, selectedNode.Id.Value,
            "Threshold", 0, selectedNode.RiskLevel, "Combat",
            new[] { new CombatEncounterDraftEnemy(
                "enemy.threshold.doubt-fragment", "Fragment de Doute", "", "Fragile",
                1, 1, 2, new[] { "fragile" }, new[] { "skill.basic.strike" },
                Skills: [DraftBasicStrike()], EmotionalRegister: "Effroi") },
            new[] { new CombatEncounterDraftAlly("player.self", "Le Joueur", "Protagonist", new[] { "player" },
                IsProtagonist: true, EmotionalRegister: "Memoire", CharacterInstanceId: Guid.NewGuid()) });

        draftGenerator
            .Setup(g => g.GenerateAsync(It.IsAny<CombatEncounterDraftContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedDraft);

        var runtimeFactory = new CombatFactory();

        var handler = new ResolveCurrentEventCommandHandler(
            repository.Object,
            dispatcher.Object,
            contentResolver.Object,
            catalogGateway.Object,
            draftGenerator.Object,
            runtimeFactory,
            new TacticalCombatFactory(),
            CreateTacticalEnemyTurnDriver(),
            new Mock<IRewardOfferRepository>().Object,
            new RewardOfferFactory(new Mock<Leds.GameEngine.Application.Combats.ICombatRiskProfileResolver>().Object, Mock.Of<ICatalogContentGateway>(), new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>())),
            Mock.Of<IClock>());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.EncounterDraft.Should().NotBeNull();
        response.EncounterDraft!.EncounterType.Should().Be("Combat");
        response.EncounterDraft.Enemies.Should().NotBeEmpty();
        response.EncounterDraft.Allies.Should().NotBeEmpty();
        response.EncounterDraft.Enemies.Should().Contain(e =>
            e.EnemyKey == "enemy.threshold.doubt-fragment");

        response.TacticalCombat!.SkillDescriptions.Should().Contain(
            "skill.basic.strike", "Inflige un coup de mêlée.");
        catalogGateway.Verify(gateway => gateway.ListSkillDefinitionsByKeysAsync(
            It.Is<IReadOnlyCollection<string>>(keys => keys.Contains("skill.basic.strike")),
            It.IsAny<CancellationToken>()), Times.Once);

        var expectedRoomKey = hasCatalogBinding ? "room.halldentree" : null;
        var expectedSeed = mode == RunMode.Normal ? run.Seed : null;
        draftGenerator.Verify(generator => generator.GenerateAsync(
            It.Is<CombatEncounterDraftContext>(context => context.RoomKey == expectedRoomKey
                && context.InfiniteWayEncounterSeed == expectedSeed
                && context.HeroLevel == expectedReferenceLevel
                && context.NodeId == selectedNode.Id.Value),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldIncludeHimLitNarrativeFragments_ForFinalBossEvent()
    {
        var run = TestGameEngineFactory.CreateRun(NodeEventType.FinalBoss);
        var selectedNode = run.CurrentRoom.AvailableNodes.First();
        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var dispatcher = CreateDispatcherMock(NodeEventResolutionKind.FinalBossEncounterStarted);

        var himlitNpc = new CatalogNpcDefinition(
            Key: "npc.himlit",
            DisplayName: "Him'Lit",
            Description: "Le Seigneur du Palais.",
            Tags: [],
            CompatibleRoomTypes: [],
            CompatibleRoomClimates: [],
            DialogueGraph: new CatalogNpcDialogueGraph(
                "npc.himlit.dialogue", "1.0", "rencontre-p1-calme",
                new Dictionary<string, CatalogNpcDialogueNode>
                {
                    ["rencontre-p1-calme"] = new CatalogNpcDialogueNode(
                        "rencontre-p1-calme", "Him'Lit",
                        ["Tiens. Une neuvième chambre, et vous tenez encore debout."],
                        [])
                }));

        var catalogGateway = new Mock<ICatalogContentGateway>();

        // LoadBattleSkillMetadataAsync always looks up enemy/party skill keys against the
        // catalog to enrich them with status effects; an unconfigured mock returns null
        // here (Moq's default for a reference-type Task<T> result), which NREs on the
        // foreach inside it. An empty catalog is a legitimate answer for these tests.
        catalogGateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<CatalogSkillDefinition>());
        catalogGateway
            .Setup(g => g.ListNpcDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { himlitNpc });

        var draftGenerator = new Mock<ICombatEncounterDraftGenerator>();
        var expectedDraft = new CombatEncounterDraft(
            run.Id.Value, run.CurrentRoom.Id.Value, selectedNode.Id.Value,
            "Threshold", 0, selectedNode.RiskLevel, "FinalBoss",
            new[] { new CombatEncounterDraftEnemy(
                "canon.enemy.himlit", "Him'Lit", "", "Boss",
                1, 1, 2, new[] { "boss" }, new[] { "skill.basic.strike" },
                Skills: [DraftBasicStrike()], EmotionalRegister: "Effroi") },
            new[] { new CombatEncounterDraftAlly("player.self", "Le Joueur", "Protagonist", new[] { "player" },
                IsProtagonist: true, EmotionalRegister: "Memoire", CharacterInstanceId: Guid.NewGuid()) });

        draftGenerator
            .Setup(g => g.GenerateAsync(It.IsAny<CombatEncounterDraftContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedDraft);

        var runtimeFactory = new CombatFactory();

        var handler = new ResolveCurrentEventCommandHandler(
            repository.Object,
            dispatcher.Object,
            CreateContentResolverMock().Object,
            catalogGateway.Object,
            draftGenerator.Object,
            runtimeFactory,
            new TacticalCombatFactory(),
            CreateTacticalEnemyTurnDriver(),
            new Mock<IRewardOfferRepository>().Object,
            new RewardOfferFactory(new Mock<Leds.GameEngine.Application.Combats.ICombatRiskProfileResolver>().Object, Mock.Of<ICatalogContentGateway>(), new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>())),
            Mock.Of<IClock>());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.EncounterDraft.Should().NotBeNull();
        response.EncounterDraft!.EncounterType.Should().Be("FinalBoss");
        response.TacticalCombat.Should().NotBeNull();
        response.Outcome.NarrativeFragments.Should().Contain(f =>
            f.Speaker == "Him'Lit"
            && f.Text == "Tiens. Une neuvième chambre, et vous tenez encore debout.");
        // The FinalBoss branch never asks for player choices, so nothing else ever
        // closes out the NPC encounter it opens to read TimesMet — it must end it
        // itself, or ActiveNpcKey stays dangling on "npc.himlit".
        run.ActiveNpcKey.Should().BeNull();
    }

    [Fact]
    public async Task Handle_ShouldIncludePersistedCombat_ForCombatEvent()
    {
        var run = TestGameEngineFactory.CreateRun(NodeEventType.Combat);
        var selectedNode = run.CurrentRoom.AvailableNodes.First();
        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var dispatcher = CreateDispatcherMock(NodeEventResolutionKind.CombatStarted);

        var contentResolver = new Mock<IEventContentResolver>();
        contentResolver
            .Setup(r => r.ResolveAsync(It.IsAny<EventContentResolutionContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result<ResolvedNodeEventContent>.Success(
                new ResolvedCombatEventContent(
                    EventTemplateKey: "event-combat-shadow-v1",
                    EventTemplateVersion: "1.0.0",
                    Tags: new[] { "combat" },
                    EnemyTemplateKey: "enemy-shadow-v1",
                    EnemyTemplateVersion: "1.0.0",
                    RiskLevel: selectedNode.RiskLevel)));

        var catalogGateway = new Mock<ICatalogContentGateway>();

        // LoadBattleSkillMetadataAsync always looks up enemy/party skill keys against the
        // catalog to enrich them with status effects; an unconfigured mock returns null
        // here (Moq's default for a reference-type Task<T> result), which NREs on the
        // foreach inside it. An empty catalog is a legitimate answer for these tests.
        catalogGateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<CatalogSkillDefinition>());
        var draftEnemy = new CatalogEnemyDefinition(
            "enemy.threshold.doubt-fragment", "Fragment de Doute", "", "Fragile",
            new[] { "Threshold" }, 1, 1, 2, new[] { "fragile" }, new[] { "skill.basic.strike" },
            Menace: 1);

        catalogGateway
            .Setup(g => g.ListCompatibleEnemyDefinitionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { draftEnemy });

        var draftGenerator = new Mock<ICombatEncounterDraftGenerator>();
        var expectedDraft = new CombatEncounterDraft(
            run.Id.Value, run.CurrentRoom.Id.Value, selectedNode.Id.Value,
            "Threshold", 0, selectedNode.RiskLevel, "Combat",
            new[] { new CombatEncounterDraftEnemy(
                "enemy.threshold.doubt-fragment", "Fragment de Doute", "", "Fragile",
                1, 1, 2, new[] { "fragile" }, new[] { "skill.basic.strike" },
                Skills: [DraftBasicStrike()], EmotionalRegister: "Effroi") },
            new[] { new CombatEncounterDraftAlly("player.self", "Le Joueur", "Protagonist", new[] { "player" },
                IsProtagonist: true, EmotionalRegister: "Memoire", CharacterInstanceId: Guid.NewGuid()) });

        draftGenerator
            .Setup(g => g.GenerateAsync(It.IsAny<CombatEncounterDraftContext>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(expectedDraft);

        var runtimeFactory = new CombatFactory();

        var handler = new ResolveCurrentEventCommandHandler(
            repository.Object,
            dispatcher.Object,
            contentResolver.Object,
            catalogGateway.Object,
            draftGenerator.Object,
            runtimeFactory,
            new TacticalCombatFactory(),
            CreateTacticalEnemyTurnDriver(),
            new Mock<IRewardOfferRepository>().Object,
            new RewardOfferFactory(new Mock<Leds.GameEngine.Application.Combats.ICombatRiskProfileResolver>().Object, Mock.Of<ICatalogContentGateway>(), new EnemyLootRewardBuilder(Mock.Of<ICatalogContentGateway>())),
            Mock.Of<IClock>());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.EncounterDraft.Should().NotBeNull();
        response.EncounterDraft!.EncounterType.Should().Be("Combat");
        response.EncounterDraft.Enemies.Should().Contain(e =>
            e.EnemyKey == "enemy.threshold.doubt-fragment");
        response.TacticalCombat.Should().NotBeNull();
        response.Run.ActiveCombatId.Should().Be(response.TacticalCombat!.Id);
        run.ActiveTacticalCombat.Should().NotBeNull();
        run.ActiveTacticalCombat!.Id.Value.Should().Be(response.TacticalCombat.Id);
    }

    [Fact]
    public async Task Handle_ShouldNotIncludeEncounterDraft_ForNonCombatEvent()
    {
        var run = TestGameEngineFactory.CreateRun(NodeEventType.Item);
        var selectedNode = run.CurrentRoom.AvailableNodes.First();
        TestGameEngineFactory.EnterNode(run, selectedNode);

        var repository = new Mock<IRunRepository>();
        repository
            .Setup(repo => repo.GetByIdAsync(run.Id, CancellationToken.None))
            .ReturnsAsync(run);

        var handler = CreateHandler(repository, CreateDispatcherMock());

        var response = await handler.Handle(
            new ResolveCurrentEventCommand(run.Id.Value),
            CancellationToken.None);

        response.EncounterDraft.Should().BeNull();
    }

    private static CombatEncounterDraftSkill DraftBasicStrike() => new(
        "skill.basic.strike",
        "Frappe",
        "Attaque de base.",
        "Damage",
        "SingleEnemy",
        "Damage",
        0,
        0,
        10,
        [],
        EmotionalRegister: "Neutral");
}
