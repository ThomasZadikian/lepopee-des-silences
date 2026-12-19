using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.EncounterDrafts;

public sealed class CombatEncounterDraftGeneratorTests
{
    private static readonly CatalogEnemyDefinition FragmentDoute = new(
        Key: "enemy.threshold.doubt-fragment",
        DisplayName: "Fragment de Doute",
        Description: "Un éclat de silence.",
        Archetype: "Fragile",
        CompatibleRoomTypes: new[] { "Threshold" },
        BaseDifficulty: 1,
        MinRiskLevel: 1,
        MaxRiskLevel: 2,
        Tags: new[] { "threshold", "fragile" },
        SkillKeys: new[] { "skill.basic.strike" },
        Menace: 1,
        Registre: "neutral");

    private static readonly CatalogEnemyDefinition ResistanceInterieure = new(
        Key: "enemy.threshold.inner-resistance",
        DisplayName: "Résistance Intérieure",
        Description: "La première défense.",
        Archetype: "Guard",
        CompatibleRoomTypes: new[] { "Threshold" },
        BaseDifficulty: 2,
        MinRiskLevel: 2,
        MaxRiskLevel: 3,
        Tags: new[] { "threshold", "guard" },
        SkillKeys: new[] { "skill.basic.strike", "skill.basic.shield" },
        Menace: 2,
        Registre: "neutral");

    private static readonly CatalogSkillDefinition SkillStrike = new(
        Key: "skill.basic.strike",
        DisplayName: "Frappe",
        Description: "Une attaque de base.",
        SkillType: "Damage",
        TargetingType: "SingleEnemy",
        EffectType: "Damage",
        ManaCost: 5,
        ChargeCost: 0,
        BasePower: 10,
        Tags: ["basic", "damage"],
        EmotionalRegister: "neutral");

    private static readonly CatalogSkillDefinition SkillShield = new(
        Key: "skill.basic.shield",
        DisplayName: "Bouclier",
        Description: "Un bouclier protecteur.",
        SkillType: "Defense",
        TargetingType: "Self",
        EffectType: "Buff",
        ManaCost: 4,
        ChargeCost: 0,
        BasePower: 0,
        Tags: ["basic", "shield"],
        EmotionalRegister: "neutral");

    private static readonly CatalogSkillDefinition SkillDisable = new(
        Key: "skill.basic.disable",
        DisplayName: "Neutralisation",
        Description: "Désactive les capacités ennemies.",
        SkillType: "Debuff",
        TargetingType: "SingleEnemy",
        EffectType: "Debuff",
        ManaCost: 8,
        ChargeCost: 1,
        BasePower: 0,
        Tags: ["basic", "disable"],
        EmotionalRegister: "neutral");

    private static readonly IReadOnlyCollection<CatalogSkillDefinition> AllTestSkills =
        [SkillStrike, SkillShield, SkillDisable];

    private static readonly CombatEncounterDraftContext DefaultContext = new(
        RunId: Guid.NewGuid(),
        RoomId: Guid.NewGuid(),
        NodeId: Guid.NewGuid(),
        RoomType: "Threshold",
        RoomIndex: 0,
        RiskLevel: 2,
        EncounterType: "Combat",
        EnemyCount: 1,
        PartyAllies:
        [
            new CombatEncounterDraftAlly(
                AllyKey: "player.self",
                DisplayName: "Protagonist",
                Role: "Protagonist",
                Tags: ["player"],
                EmotionalRegister: "memoire",
                IsProtagonist: true,
                MaxVitality: 100,
                AttackPower: 10,
                Defense: 10,
                CharacterInstanceId: Guid.NewGuid())
        ]);

    [Fact]
    public async Task PalierMapUsesTheMostDangerousResidentOfTheActualOrdinaryCombat()
    {
        const string roomKey = "room.palier";
        var residents = new[] { "canon.enemy.copiste-aveugle", "canon.enemy.echo-politesse",
            "canon.enemy.page-inachevee", "canon.enemy.porteur-plateau" };
        var enemies = residents.Select(key => FragmentDoute with
            { Key = key, DisplayName = key, BoundRoomKeys = [roomKey] }).Concat(
            [
                FragmentDoute with { Key = "boss.tome-ouvert", Archetype = "Boss", BoundRoomKeys = [roomKey] },
                FragmentDoute with { Key = "canon.enemy.sentinelle-seuil", BoundRoomKeys = ["room.halldentree"] },
            ]).ToArray();
        var catalog = CreateGatewayWithSkills(enemies);
        catalog.Setup(gateway => gateway.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(enemies);

        var stage = new CombatEncounterDraftGenerator(catalog.Object,
            new EncounterCompositionPolicy(),
            new CombatRiskProfileResolver());
        var profile = new HardcodedRoomTypeGenerationProfileProvider();
        var type = RoomType.Memory;
        var encountered = new HashSet<string>();

        for (var trial = 0; trial < 8; trial++)
        {
            var room = InfiniteWayRoomGraph.Create(0, type,
                "Memory", false, null, profile.GetProfile(type), new Random(trial), [], isPalier: true);
            room.AttachCatalogBinding(new(roomKey, "Palier", null, null, null, null, null, false));
            var run = Run.StartNew(Guid.NewGuid(), $"palier-roster-{trial}",
                Room.InfiniteWayLayout, "test", room, DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

            var previews = await stage.GetPreviewsAsync(run, CancellationToken.None);
            previews.Should().HaveCount(room.Nodes.Count(node => node.EventType == NodeEventType.Combat));
            foreach (var preview in previews)
            {
                var draft = await stage.GenerateAsync(DefaultContext with
                {
                    RunId = run.Id.Value, RoomId = room.Id.Value, NodeId = preview.NodeId,
                    RoomKey = roomKey, RoomType = "Memory", InfiniteWayEncounterSeed = run.Seed,
                });
                draft.Enemies.Select(enemy => enemy.EnemyKey).Should().OnlyContain(key => residents.Contains(key));
                draft.Enemies.Should().HaveCountGreaterThan(0).And.HaveCountLessThan(4);
                var leader = draft.Enemies.MaxBy(enemy => CampaignRoomRarity.Priority(enemy.Rarity!))!;
                leader.EnemyKey.Should().Be(preview.EnemyKey);
                leader.Rarity.Should().Be(preview.Rarity);
                encountered.UnionWith(draft.Enemies.Select(enemy => enemy.EnemyKey));
            }
        }

        encountered.Should().BeEquivalentTo(residents);
    }

    private static Mock<ICatalogContentGateway> CreateGatewayWithSkills(
        CatalogEnemyDefinition[] enemies)
    {
        var gateway = new Mock<ICatalogContentGateway>();
        gateway
            .Setup(g => g.ListCompatibleEnemyDefinitionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(enemies);

        gateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyCollection<string> keys, CancellationToken _) =>
                AllTestSkills.Where(s =>
                    keys.Any(k => string.Equals(k, s.Key, StringComparison.OrdinalIgnoreCase)))
                    .ToArray());

        return gateway;
    }

    private static Mock<IEncounterCompositionPolicy> CreatePolicyThatReturns(
        CatalogEnemyDefinition[] enemies)
    {
        var policy = new Mock<IEncounterCompositionPolicy>();
        policy
            .Setup(p => p.Compose(It.IsAny<EncounterCompositionContext>()))
            .Returns(new EncounterCompositionResult(
                DifficultyBudget: 5,
                EnemyCount: enemies.Length,
                SelectedEnemies: enemies));
        return policy;
    }

    private static CombatEncounterDraftGenerator CreateGenerator(
        Mock<ICatalogContentGateway> gateway,
        Mock<IEncounterCompositionPolicy>? policy = null)
    {
        policy ??= CreatePolicyThatReturns([FragmentDoute]);
        var riskProfileResolver = new Mock<ICombatRiskProfileResolver>();
        riskProfileResolver
            .Setup(r => r.Resolve(It.IsAny<Leds.GameEngine.Domain.Nodes.NodeEventType>(), It.IsAny<int>()))
            .Returns(new Leds.GameEngine.Domain.Combats.CombatRiskProfile(
                Leds.GameEngine.Domain.Combats.CombatTier.Normal,
                Leds.GameEngine.Domain.Combats.RiskTier.Tendu,
                1.0, 1.0, 0));
        return new CombatEncounterDraftGenerator(gateway.Object, policy.Object, riskProfileResolver.Object);
    }

    [Fact]
    public async Task GenerateAsync_ShouldUseCompatibleEnemiesFromCatalogGateway()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Should().NotBeNull();
        draft.Enemies.Should().NotBeEmpty();
        draft.Enemies.Single().EnemyKey.Should().Be("enemy.threshold.doubt-fragment");
    }

    [Theory]
    [InlineData("Common", 0)]
    [InlineData("Uncommon", 25)]
    [InlineData("Rare", 75)]
    [InlineData("Epic", 125)]
    [InlineData("Legendary", 175)]
    [InlineData("Chromatic", 225)]
    public async Task GenerateAsync_ShouldPreserveCatalogRarityThroughCombatPersistence(string rarity, int expectedPercent)
    {
        var definition = FragmentDoute with { Rarity = rarity };
        var generator = CreateGenerator(CreateGatewayWithSkills([definition]), CreatePolicyThatReturns([definition]));

        // The encounter is a standard combat; a Rare Catalog definition must not turn
        // it into a rare encounter, and it must not lose rarity on re-opening the combat.
        var draft = await generator.GenerateAsync(DefaultContext);
        draft.EncounterType.Should().Be("Combat");
        CombatEncounterDraftEnemyDto.FromDomain(draft.Enemies.Single()).Rarity.Should().Be(rarity);

        var factory = new CombatFactory();
        var roster = factory.BuildRoster(CombatId.New(), draft);
        roster.Allies.Single().Rarity.Should().BeNull();
        var enemy = roster.Enemies.Single();
        var ordinary = factory.BuildRoster(CombatId.New(),
            draft with { Enemies = [draft.Enemies.Single() with { Rarity = null }] }).Enemies.Single();
        int Boosted(int value) => (int)Math.Round(value * (1m + expectedPercent / 100m), MidpointRounding.AwayFromZero);
        enemy.MaxVitality.Should().Be(Boosted(ordinary.MaxVitality));
        enemy.EffectiveAttackPower.Should().Be(Boosted(ordinary.EffectiveAttackPower));
        enemy.EffectiveSpeed.Should().Be(Boosted(ordinary.EffectiveSpeed));

        var stored = CombatPersistenceMapper.ToEntity(enemy, Guid.NewGuid());
        stored.Rarity.Should().Be(rarity);
        var reloaded = CombatPersistenceMapper.ToDomain(stored);
        var dto = CombatantRuntimeDto.FromDomain(reloaded, 0, TestEmotionalAffinityMatrix.Create());
        dto.Rarity.Should().Be(rarity);
        dto.RarityStatBonusPercent.Should().Be(expectedPercent);
        dto.MaxVitality.Should().Be(enemy.MaxVitality);
    }

    [Fact]
    public async Task GenerateAsync_OrdinaryNodesOfTheSameRoomCanHaveDifferentEnemyRarity()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([FragmentDoute]);
        var generator = CreateGenerator(gateway);
        var context = DefaultContext with
        {
            RunId = Guid.Parse("00000000-0000-0000-0000-00000000002a"),
            RoomId = Guid.Parse("00000000-0000-0000-0000-000000000063"),
            NodeId = Guid.Parse("00000000-0000-0000-0000-0000000002ca"),
            InfiniteWayEncounterSeed = "chromatic-node",
        };

        (await generator.GenerateAsync(context)).Enemies.Single().Rarity.Should().Be("Chromatic");
        (await generator.GenerateAsync(context)).Enemies.Single().Rarity.Should().Be("Chromatic");
        var ordinaryNode = context with { NodeId = Guid.Parse("00000000-0000-0000-0000-000000000064") };
        (await generator.GenerateAsync(ordinaryNode)).Enemies.Single().Rarity.Should().Be("Common");
    }

    [Fact]
    public async Task GenerateAsync_ShouldFilterByRoomTypeAndRiskLevel_ThroughGateway()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        await generator.GenerateAsync(DefaultContext);

        gateway.Verify(g => g.ListCompatibleEnemyDefinitionsAsync(
            "Threshold", 2, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateAsync_InfiniteWayUsesExactRoomResidentsBeforeCoarseCatalogFilters()
    {
        const string room = "room.couloirs";
        var resident = ResistanceInterieure with
        {
            CompatibleRoomTypes = ["Memory"],
            BoundRoomKeys = [room],
            MinRiskLevel = 3
        };
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        gateway.Setup(g => g.ListActiveEnemyDefinitionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([FragmentDoute, resident]);

        var policy = new Mock<IEncounterCompositionPolicy>();
        var realPolicy = new Leds.GameEngine.Infrastructure.Combats.EncounterComposition.EncounterCompositionPolicy();
        policy.Setup(p => p.Compose(It.IsAny<EncounterCompositionContext>()))
            .Returns((EncounterCompositionContext context) => realPolicy.Compose(context));

        var draft = await CreateGenerator(gateway, policy).GenerateAsync(
            DefaultContext with { RoomKey = room, InfiniteWayEncounterSeed = "test-seed" });

        draft.Enemies.Count.Should().BeInRange(1, 3);
        draft.Enemies.Should().OnlyContain(enemy => enemy.EnemyKey == resident.Key);
        draft.Enemies.SelectMany(enemy => enemy.Skills).Should().Contain(skill => skill.Key == SkillShield.Key);
        gateway.Verify(g => g.ListCompatibleEnemyDefinitionsAsync(
            It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GenerateAsync_ShouldCreatePlayerAlly()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Allies.Should().NotBeEmpty();
        draft.Allies.Should().Contain(a => a.AllyKey == "player.self");
        draft.Allies.Should().Contain(a => a.Role == "Protagonist");
    }

    [Fact]
    public async Task GenerateAsync_ShouldPreserveEnemySkillKeys()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Enemies.Single().SkillKeys.Should().BeEquivalentTo("skill.basic.strike");
    }

    [Fact]
    public async Task GenerateAsync_ShouldPreserveEnemyTags()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Enemies.Single().Tags.Should().BeEquivalentTo("threshold", "fragile");
    }

    [Fact]
    public async Task GenerateAsync_ShouldPopulateDraftMetadata()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var ctx = DefaultContext;
        var draft = await generator.GenerateAsync(ctx);

        draft.RunId.Should().Be(ctx.RunId);
        draft.RoomId.Should().Be(ctx.RoomId);
        draft.NodeId.Should().Be(ctx.NodeId);
        draft.RoomType.Should().Be("Threshold");
        draft.RoomIndex.Should().Be(ctx.RoomIndex);
        draft.RiskLevel.Should().Be(ctx.RiskLevel);
        draft.EncounterType.Should().Be("Combat");
    }

    [Fact]
    public async Task GenerateAsync_ShouldResolveEnemySkillDefinitions()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        var enemy = draft.Enemies.Single();
        enemy.Skills.Should().NotBeEmpty();
        enemy.Skills.Should().Contain(s => s.Key == "skill.basic.strike");
        enemy.Skills.Single().DisplayName.Should().Be("Frappe");
        enemy.Skills.Single().ManaCost.Should().Be(5);
    }

    [Fact]
    public async Task GenerateAsync_ShouldBatchLoadSkillDefinitions()
    {
        var gateway = new Mock<ICatalogContentGateway>();
        gateway
            .Setup(g => g.ListCompatibleEnemyDefinitionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { ResistanceInterieure });

        gateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([SkillStrike, SkillShield]);

        var generator = CreateGenerator(gateway);

        await generator.GenerateAsync(DefaultContext);

        gateway.Verify(g => g.ListSkillDefinitionsByKeysAsync(
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GenerateAsync_ShouldAttachSkillsToEachEnemy()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute, ResistanceInterieure]);
        var policy = CreatePolicyThatReturns([FragmentDoute, ResistanceInterieure]);
        var generator = CreateGenerator(gateway, policy);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Enemies.Should().HaveCount(2);
        draft.Enemies.Should().AllSatisfy(e => e.Skills.Should().NotBeEmpty());
    }

    [Fact]
    public async Task GenerateAsync_ShouldThrow_WhenEnemyReferencesMissingSkillDefinition()
    {
        var unknownSkillEnemy = FragmentDoute with
        {
            SkillKeys = ["skill.unknown.missing"]
        };

        var gateway = new Mock<ICatalogContentGateway>();
        gateway
            .Setup(g => g.ListCompatibleEnemyDefinitionsAsync(
                It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { unknownSkillEnemy });

        gateway
            .Setup(g => g.ListSkillDefinitionsByKeysAsync(
                It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var policy = CreatePolicyThatReturns([unknownSkillEnemy]);
        var generator = CreateGenerator(gateway, policy);

        var act = () => generator.GenerateAsync(DefaultContext);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*Missing skill definitions for keys: skill.unknown.missing*");
    }

    [Fact]
    public async Task GenerateAsync_ShouldNotExecuteSkills()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var generator = CreateGenerator(gateway);

        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Enemies.Single().Skills.Should().NotBeEmpty();
        draft.Enemies.Single().Skills.Single().ManaCost.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task GenerateAsync_ShouldBeDeterministic_ForSameInput()
    {
        var gateway = CreateGatewayWithSkills([ResistanceInterieure, FragmentDoute]);
        var policy = CreatePolicyThatReturns([FragmentDoute, ResistanceInterieure]);
        var generator = CreateGenerator(gateway, policy);

        var draft1 = await generator.GenerateAsync(DefaultContext);
        var draft2 = await generator.GenerateAsync(DefaultContext);

        draft1.Enemies.Select(e => e.EnemyKey)
            .Should().Equal(draft2.Enemies.Select(e => e.EnemyKey));
    }

    [Fact]
    public async Task GenerateAsync_ShouldUseEnemiesSelectedByCompositionPolicy()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute, ResistanceInterieure]);
        var policy = new Mock<IEncounterCompositionPolicy>();
        policy
            .Setup(p => p.Compose(It.IsAny<EncounterCompositionContext>()))
            .Returns(new EncounterCompositionResult(
                DifficultyBudget: 3,
                EnemyCount: 2,
                SelectedEnemies: new[] { FragmentDoute, ResistanceInterieure }));

        var riskProfileResolver = new Mock<ICombatRiskProfileResolver>();
        riskProfileResolver
            .Setup(r => r.Resolve(It.IsAny<Leds.GameEngine.Domain.Nodes.NodeEventType>(), It.IsAny<int>()))
            .Returns(new Leds.GameEngine.Domain.Combats.CombatRiskProfile(
                Leds.GameEngine.Domain.Combats.CombatTier.Normal,
                Leds.GameEngine.Domain.Combats.RiskTier.Tendu,
                1.0, 1.0, 0));

        var generator = new CombatEncounterDraftGenerator(gateway.Object, policy.Object, riskProfileResolver.Object);
        var draft = await generator.GenerateAsync(DefaultContext);

        draft.Enemies.Should().HaveCount(2);
        draft.Enemies.Should().Contain(e => e.EnemyKey == FragmentDoute.Key);
        draft.Enemies.Should().Contain(e => e.EnemyKey == ResistanceInterieure.Key);
    }

    [Theory]
    [InlineData("Elite")]
    [InlineData("Rare")]
    public async Task GenerateAsync_ShouldNotApplyLegacyEncounterStatBonus(string historicalLabel)
    {
        var preferredEnemy = ResistanceInterieure with { AttackPower = 10, Defense = 10 };
        var escortEnemy = FragmentDoute with { AttackPower = 10, Defense = 10 };

        var gateway = CreateGatewayWithSkills([preferredEnemy, escortEnemy]);
        var policy = new Mock<IEncounterCompositionPolicy>();
        policy
            .Setup(p => p.Compose(It.IsAny<EncounterCompositionContext>()))
            .Returns(new EncounterCompositionResult(
                DifficultyBudget: 5,
                EnemyCount: 2,
                SelectedEnemies: new[] { preferredEnemy, escortEnemy }));

        var context = DefaultContext with { EncounterType = historicalLabel };
        var generator = CreateGenerator(gateway, policy);

        var draft = await generator.GenerateAsync(context);

        var preferred = draft.Enemies.Single(e => e.EnemyKey == preferredEnemy.Key);
        var escort = draft.Enemies.Single(e => e.EnemyKey == escortEnemy.Key);

        draft.EncounterType.Should().Be("Combat");
        preferred.AttackPower.Should().Be(10);
        preferred.Defense.Should().Be(10);
        escort.AttackPower.Should().Be(10);
        escort.Defense.Should().Be(10);
    }

    [Fact]
    public async Task GenerateAsync_ShouldThrow_WhenCompositionPolicyThrows()
    {
        var gateway = CreateGatewayWithSkills([FragmentDoute]);
        var policy = new Mock<IEncounterCompositionPolicy>();
        policy
            .Setup(p => p.Compose(It.IsAny<EncounterCompositionContext>()))
            .Throws(new InvalidOperationException("Policy failure"));

        var riskProfileResolver = new Mock<ICombatRiskProfileResolver>();
        var generator = new CombatEncounterDraftGenerator(gateway.Object, policy.Object, riskProfileResolver.Object);
        var act = () => generator.GenerateAsync(DefaultContext);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("Policy failure");
    }
}
