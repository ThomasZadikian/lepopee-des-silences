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
        await CatalogContractFixture.SeedAsync(context);
        (await context.EnemyDefinitions.SingleAsync(e => e.Key == "fixture.enemy.sentinel")).Key = "canon.enemy.veilleur-tapis";
        (await context.SkillDefinitions.SingleAsync(e => e.Key == "fixture.skill.mist")).Key = "canon.skill.dictee";
        (await context.ItemDefinitions.SingleAsync(e => e.Key == "fixture.item.lantern")).Key = "item.palace-forge-shard";
        (await context.RoomDefinitions.SingleAsync(e => e.Key == "fixture.room.sandbox")).Key = "room.halldentree";
        (await context.WorldDefinitions.SingleAsync(e => e.Key == "fixture-sandbox")).Key = "palais";
        await context.SaveChangesAsync();
        var ct = CancellationToken.None;
        var enemies = new EfEnemyDefinitionReadStore(context);
        var skills = new EfSkillDefinitionReadStore(context);
        var worlds = new EfWorldDefinitionReadStore(context);
        var rooms = new EfRoomDefinitionReadStore(context);
        var items = new EfItemDefinitionReadStore(context);

        (await enemies.ListActiveAsync(ct)).Should().NotBeEmpty().And.NotContain(e => RetiredPalaceContent.Enemy(e.Key.Value));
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
