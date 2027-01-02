using FluentAssertions;
using Leds.Catalog.Domain.CatalogContent;
using Leds.Catalog.Infrastructure.ReadStores.Ef;
using Leds.Catalog.Infrastructure.Persistence;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.IntegrationTests.Persistence;

[Collection("CatalogPostgres")]
public sealed class CatalogIntegrityValidatorTests
{
    private readonly CatalogPostgresFixture _fixture;

    public CatalogIntegrityValidatorTests(CatalogPostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Valid_contract_fixtures_should_pass_the_cross_definition_publication_gate()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);
        var validator = new CatalogIntegrityValidator(context);

        var act = () => validator.ValidateAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Validate_should_fail_when_a_dialogue_choice_references_a_missing_node()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);

        var npc = await context.NpcDefinitions.FirstAsync();
        npc.DialogueGraphJson = """
            {
              "key": "npc.broken.dialogue",
              "version": "1.0",
              "entryNodeKey": "start",
              "nodes": {
                "start": {
                  "key": "start",
                  "speaker": "Test",
                  "lines": ["..."],
                  "choices": [
                    { "key": "go", "label": "...", "requirements": [], "consequences": [], "nextNodeKey": "does-not-exist" }
                  ]
                }
              }
            }
            """;
        await context.SaveChangesAsync();

        var validator = new CatalogIntegrityValidator(context);

        var act = () => validator.ValidateAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*references missing node 'does-not-exist'*");
    }

    [Fact]
    public async Task Validate_should_fail_when_a_dialogue_node_has_duplicate_choice_keys()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);

        var npc = await context.NpcDefinitions.FirstAsync();
        npc.DialogueGraphJson = """
            {
              "key": "npc.broken.dialogue",
              "version": "1.0",
              "entryNodeKey": "start",
              "nodes": {
                "start": {
                  "key": "start",
                  "speaker": "Test",
                  "lines": ["..."],
                  "choices": [
                    { "key": "go", "label": "A", "requirements": [], "consequences": [] },
                    { "key": "go", "label": "B", "requirements": [], "consequences": [] }
                  ]
                }
              }
            }
            """;
        await context.SaveChangesAsync();

        var validator = new CatalogIntegrityValidator(context);

        var act = () => validator.ValidateAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*duplicate choice key 'go'*");
    }

    [Fact]
    public async Task Validate_should_fail_when_the_entry_node_does_not_exist()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);

        var npc = await context.NpcDefinitions.FirstAsync();
        npc.DialogueGraphJson = """
            {
              "key": "npc.broken.dialogue",
              "version": "1.0",
              "entryNodeKey": "does-not-exist",
              "nodes": {
                "start": { "key": "start", "speaker": "Test", "lines": ["..."], "choices": [] }
              }
            }
            """;
        await context.SaveChangesAsync();

        var validator = new CatalogIntegrityValidator(context);

        var act = () => validator.ValidateAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*entry node 'does-not-exist' does not exist*");
    }

    [Fact]
    public async Task Validate_should_not_gate_publication_on_legacy_enemy_menace()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);

        var enemy = await context.EnemyDefinitions.FirstAsync();
        enemy.MenaceLevel = 0;
        await context.SaveChangesAsync();

        var act = () => new CatalogIntegrityValidator(context).ValidateAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Validate_should_reject_active_legacy_stat_point_offerings()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);

        var npc = await context.NpcDefinitions.FirstAsync();
        npc.OfferingsJson = """
            [{
              "key": "offer.legacy-stat-point",
              "kind": "StatPoint",
              "targetKey": null,
              "amount": 1,
              "isMajor": false,
              "unlockConditions": []
            }]
            """;
        await context.SaveChangesAsync();

        var act = () => new CatalogIntegrityValidator(context).ValidateAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*retired permanent stat-point progression*");
    }

    [Fact]
    public async Task Validate_should_fail_when_active_story_entry_step_is_missing()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);
        context.StorySequenceDefinitions.Add(new StorySequenceDefinitionEntity
        {
            Id = Guid.NewGuid(),
            Key = "story.test",
            DisplayName = "Story test",
            Version = "1.0",
            Status = "Active",
            EntryStepKey = "missing",
            CreatedAtUtc = DateTime.UtcNow,
            UpdatedAtUtc = DateTime.UtcNow,
            Steps =
            [
                new StoryStepDefinitionEntity
                {
                    Id = Guid.NewGuid(),
                    Key = "terminal",
                    Order = 1,
                    IsTerminal = true
                }
            ]
        });
        await context.SaveChangesAsync();

        var act = () => new CatalogIntegrityValidator(context).ValidateAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*entry step 'missing' does not exist*");
    }

    [Fact]
    public async Task Draft_bootstrap_should_be_idempotent_and_leave_existing_catalog_data_untouched()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);
        await CatalogDraftBootstrap.EnsureCharacterArchetypeAsync(context);
        var archetype = await context.ArchetypeDefinitions.SingleAsync();
        archetype.DisplayName = "Existing configuration";
        await context.SaveChangesAsync();

        await CatalogDraftBootstrap.EnsureCharacterArchetypeAsync(context);

        var stored = await context.ArchetypeDefinitions.AsNoTracking().SingleAsync();
        stored.DisplayName.Should().Be("Existing configuration");
        stored.Id.Should().Be(archetype.Id);
        (await context.ItemDefinitions.CountAsync()).Should().Be(7);
        (await context.SkillDefinitions.CountAsync()).Should().Be(6);
    }

    [Fact]
    public async Task RetiredHallRowsAreArchivedButNeverListedAsPlayable()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        await CatalogPalierBootstrap.ApplyAsync(context);
        var ct = CancellationToken.None;
        var enemies = new EfEnemyDefinitionReadStore(context);
        var skills = new EfSkillDefinitionReadStore(context);
        var worlds = new EfWorldDefinitionReadStore(context);
        var rooms = new EfRoomDefinitionReadStore(context);
        var items = new EfItemDefinitionReadStore(context);

        (await enemies.ListActiveAsync(ct)).Should().NotContain(e => RetiredPalaceContent.Enemy(e.Key.Value));
        (await skills.ListActiveAsync(ct)).Should().NotContain(e => RetiredPalaceContent.Skill(e.Key.Value));
        (await worlds.ListActiveAsync(ct)).Should().NotContain(e => RetiredPalaceContent.World(e.Key));
        (await rooms.ListActiveAsync(ct)).Should().NotContain(e => RetiredPalaceContent.Room(e.Key, e.WorldKey));
        (await items.ListActiveDtosAsync(ct)).Should().NotContain(e => RetiredPalaceContent.Item(e.Key));
        (await enemies.GetByKeyAsync("canon.enemy.veilleur-tapis", ct))!.Status.Should().Be(CatalogContentStatus.Deprecated);
        (await skills.GetByKeyAsync("canon.skill.dictee", ct))!.Status.Should().Be(CatalogContentStatus.Deprecated);
        (await items.GetDtoByKeyAsync("item.palace-forge-shard", ct))!.Status.Should().Be("Deprecated");
        (await context.EnemyDefinitions.AnyAsync(e => e.Key == "canon.enemy.veilleur-tapis")).Should().BeTrue();
    }

    [Fact]
    public async Task CombatHallBootstrapPublishesItsEnemiesAndStarterEquipmentIdempotently()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        var previousShard = await context.ItemDefinitions.SingleAsync(item => item.Key == "item.palace-forge-shard");
        previousShard.MaxStack = 20;
        previousShard.Description = "Tenue de traversée";
        await context.SaveChangesAsync();
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        await new CatalogIntegrityValidator(context).ValidateAsync(hallCombatLoop: true);

        var residents = await context.EnemyDefinitions.AsNoTracking().Include(enemy => enemy.StatBlock)
            .OrderBy(enemy => enemy.Key).ToArrayAsync();
        residents.Select(enemy => enemy.Key).Should().Equal("canon.enemy.majordome", "canon.enemy.porteur-plateau",
            "canon.enemy.sentinelle-seuil", "canon.enemy.veilleur-tapis");
        residents.Select(enemy => enemy.StatBlock!.MaxVitality).Should().Equal(145, 75, 105, 90);
        residents[0].Rarity.Should().Be("Rare");
        residents[0].StatBlock!.StartingGuard.Should().Be(10);
        residents.Should().OnlyContain(enemy => enemy.BoundRoomKeysJson == "[\"room.halldentree\"]");
        (await context.SkillDefinitions.CountAsync()).Should().Be(20);
        var fear = await context.SkillDefinitions.SingleAsync(skill => skill.Key == "skill.hall.butler.bow-fear");
        fear.EmotionalRegister.Should().Be("Effroi");
        fear.BasePower.Should().Be(8);
        fear.Power.Should().Be(8);
        var items = await context.ItemDefinitions.AsNoTracking().ToArrayAsync();
        items.Should().HaveCount(112);
        var tea = items.Single(item => item.Key == "item.hall.butler-tea");
        tea.EffectRunType.Should().Be("HealAndManaRestorePercent");
        tea.EffectValue.Should().Be(35);
        tea.IsUsableInCombat.Should().BeTrue();
        tea.IsUsableOutsideCombat.Should().BeTrue();
        tea.Lifecycle.Should().Be("RuntimeRunOnly");
        items.Where(item => item.FlavorTag == "HallStarter").Should().HaveCount(109)
            .And.OnlyContain(item => item.Status == "Active" && item.Lifecycle == "RuntimeRunOnly"
                && item.MaxStack == 1 && item.UsageMode == "Equip");
        var chromatic = items.Single(item => item.Key == "item.palace-chromatic-shard");
        chromatic.Rarity.Should().Be("Chromatic");
        chromatic.IsUsableOutsideCombat.Should().BeFalse();
        chromatic.IsUsableInCombat.Should().BeFalse();
        var variants = items.Where(item => item.Rarity == "Chromatic" && item.FlavorTag == "HallStarter").ToArray();
        variants.Should().HaveCount(44);
        variants.Should().NotContain(item => item.Key == "item.palace-starter.casque.chromatic.defense");
        variants.Single(item => item.Key == "item.palace-starter.casque.chromatic.magicattack")
            .Description.Should().Be("+15 de défense physique. +5 d’attaque magique.");
        var shard = items.Single(item => item.Key == "item.palace-forge-shard");
        shard.IsUsableOutsideCombat.Should().BeFalse();
        shard.MaxStack.Should().Be(100);
        shard.Id.Should().Be(previousShard.Id);
        shard.Description.Should().Contain("Tenue permanente");
        items.Where(item => item.Category is "Weapon" or "Equipment" or "Relic")
            .Should().OnlyContain(item => item.Key.StartsWith("item.palace-starter.", StringComparison.Ordinal));
        items.Single(item => item.Key == "item.palace-starter.casque.uncommon")
            .Description.Should().Be("+3 de défense physique.");
        items.Single(item => item.Key == "item.palace-starter.jambiere.legendary")
            .Description.Should().Be("+5 points d’esquive.");
        items.Single(item => item.Key == "item.palace-starter.epee.legendary")
            .Description.Should().Be("+30 d’attaque physique.");
        items.Single(item => item.Key == "item.palace-starter.bague.legendary")
            .Description.Should().Be("+24 de vitalité maximale.");
        items.Where(item => item.Category == "Weapon").Should().HaveCount(32)
            .And.OnlyContain(item => item.AllowedSlotsJson == "[\"MainWeapon\"]");
        items.Single(item => item.Key == "item.palace-starter.jambiere").EquipmentEffectsJson.Should().Contain("Evasion");
        items.Single(item => item.Key == "item.palace-starter.pied").EquipmentEffectsJson.Should().Contain("StartingGuard");
        var starterNpcs = await context.NpcDefinitions.AsNoTracking().Select(npc => npc.Key).ToArrayAsync();
        starterNpcs.Should().BeEquivalentTo(new[] { "npc.hall-starter-mina", "npc.hall-starter-thomas", "npc.hall-starter-mane" });
    }

    [Fact]
    public async Task PalierPublishesItsOrdinaryBestiaryAndKeepsTheHallLinkBeyondTheFirstFloor()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        var hallBefore = await context.RoomDefinitions.SingleAsync(room => room.Key == "room.halldentree");
        hallBefore.NarrativeText = "Contenu Hall déjà personnalisé";
        var sentinelBefore = await context.EnemyDefinitions.Include(enemy => enemy.StatBlock)
            .SingleAsync(enemy => enemy.Key == "canon.enemy.sentinelle-seuil");
        sentinelBefore.StatBlock!.MaxVitality = 123;
        var itemsBefore = await context.ItemDefinitions.AsNoTracking().OrderBy(item => item.Key)
            .Select(item => new { item.Id, item.Key, item.Description }).ToArrayAsync();
        await context.SaveChangesAsync();

        for (var restart = 0; restart < 2; restart++)
        {
            await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
            await CatalogPalierBootstrap.ApplyAsync(context);
            if (restart == 0)
            {
                var oldPalier = await context.RoomDefinitions.SingleAsync(room => room.Key == "room.palier");
                oldPalier.MaxDepth = 9;
                await context.SaveChangesAsync();
            }
            context.ChangeTracker.Clear();
        }
        await new CatalogIntegrityValidator(context).ValidateAsync(hallCombatLoop: true);
        var itemsAfter = await context.ItemDefinitions.AsNoTracking().OrderBy(item => item.Key)
            .Select(item => new { item.Id, item.Key, item.Description }).ToArrayAsync();
        itemsAfter.Should().Equal(itemsBefore);

        var readStore = new Leds.Catalog.Infrastructure.ReadStores.Ef.EfRoomDefinitionReadStore(context);
        var rooms = await readStore.ListActiveAsync(CancellationToken.None);
        rooms.Select(room => room.Key).Should().BeEquivalentTo("room.halldentree", "room.palier");
        var hall = rooms.Single(room => room.Key == "room.halldentree");
        hall.ReachableRoomKeys.Should().Equal("room.palier");
        hall.Id.Should().Be(hallBefore.Id);
        hall.NarrativeText.Should().Be("Contenu Hall déjà personnalisé");
        var palier = rooms.Single(room => room.Key == "room.palier");
        palier.MaxDepth.Should().Be(int.MaxValue);
        palier.ReachableRoomKeys.Should().BeEmpty();
        palier.BossDefinitionKey.Should().BeNull();

        var enemies = await context.EnemyDefinitions.AsNoTracking().Include(enemy => enemy.StatBlock).ToArrayAsync();
        var residents = enemies.Where(enemy => enemy.BoundRoomKeysJson.Contains("room.palier", StringComparison.Ordinal))
            .OrderBy(enemy => enemy.Key).ToArray();
        residents.Select(enemy => enemy.Key).Should().Equal("canon.enemy.copiste-aveugle", "canon.enemy.echo-politesse",
            "canon.enemy.page-inachevee", "canon.enemy.porteur-plateau");
        residents.Select(enemy => enemy.StatBlock!.MaxVitality).Should().Equal(46, 38, 36, 75);
        residents.Last().BoundRoomKeysJson.Should().Contain("room.halldentree");
        enemies.Should().NotContain(enemy => enemy.IsBoss);
        enemies.Single(enemy => enemy.Key == sentinelBefore.Key).StatBlock!.MaxVitality.Should().Be(123);
        (await context.SkillDefinitions.CountAsync()).Should().Be(32);
        var dictee = await context.SkillDefinitions.SingleAsync(skill => skill.Key == "canon.skill.dictee");
        dictee.EffectsJson.Should().Contain("MagicDefense").And.Contain("5000");
    }

    [Fact]
    public async Task HallBootstrapRefreshesThomasOffenseWithoutReplacingHisPublishedNpc()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        var thomas = await context.NpcDefinitions.SingleAsync(npc => npc.Key == "npc.hall-starter-thomas");
        var originalId = thomas.Id;
        thomas.Version = "hall-starter-1";
        thomas.OfferingsJson = thomas.OfferingsJson!
            .Replace("\"attackPower\":15", "\"attackPower\":12", StringComparison.Ordinal)
            .Replace("\"magicAttack\":12", "\"magicAttack\":7", StringComparison.Ordinal);
        await context.SaveChangesAsync();

        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);
        await CatalogHallCombatLoopBootstrap.ApplyAsync(context);

        var updated = await context.NpcDefinitions.AsNoTracking().SingleAsync(npc => npc.Key == "npc.hall-starter-thomas");
        updated.Id.Should().Be(originalId);
        updated.Version.Should().Be("hall-starter-2");
        using var offerings = System.Text.Json.JsonDocument.Parse(updated.OfferingsJson!);
        var kit = offerings.RootElement[0].GetProperty("companionKit");
        kit.GetProperty("attackPower").GetInt32().Should().Be(15);
        kit.GetProperty("magicAttack").GetInt32().Should().Be(12);
        kit.GetProperty("maxVitality").GetInt32().Should().Be(110);
    }

    [Fact]
    public async Task Draft_validation_should_still_reject_invalid_active_definitions()
    {
        await using var context = _fixture.CreateContext().Context;
        await CatalogContractFixture.SeedAsync(context);
        var item = await context.ItemDefinitions.SingleAsync(row => row.Key == "fixture.item.chalk");
        item.AllowedSlotsJson = "[]";
        await context.SaveChangesAsync();

        var act = () => new CatalogIntegrityValidator(context).ValidateDraftAsync();

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*equippable definitions require at least one AllowedSlot*");
    }
}
