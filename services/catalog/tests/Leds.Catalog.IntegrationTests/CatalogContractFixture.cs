using System.Text.Json;
using Leds.Catalog.Domain.Skills;
using Leds.Catalog.Infrastructure.Persistence;
using Leds.Catalog.Infrastructure.Persistence.Entities;

namespace Leds.Catalog.IntegrationTests;

/// <summary>Small synthetic data set for API and publication tests only.</summary>
public static class CatalogContractFixture
{
    private static readonly DateTime Epoch = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task SeedAsync(CatalogDbContext context, CancellationToken cancellationToken = default)
    {
        context.SkillDefinitions.AddRange(
            Skill("fixture.skill.strike", "Test strike", "Damage", "SingleEnemy", "Damage", 10),
            Skill("fixture.skill.guard", "Test guard", "Buff", "Self", "Guard", 4),
            Skill("fixture.skill.frost", "Test frost", "Damage", "SingleEnemy", "Damage", 8),
            Skill("fixture.skill.mist", "Test mist", "Debuff", "SingleEnemy", "Silence", 0),
            Skill("fixture.skill.two-effects", "Test two effects", "Buff", "Self", "Heal", 0,
            [
                new("HealOverTime", "fixture.heal", 5, 200, 100, MagnitudeIsPercentOfMax: true),
                new("GuardOverTime", "fixture.guard", 3, 200, 100)
            ]),
            Skill("fixture.skill.draft", "Test draft", "Damage", "SingleEnemy", "Damage", 1, status: "Draft"));

        context.EnemyDefinitions.AddRange(
            Enemy("sentinel", "Test sentinel", "Silence", 4, ["silence"], ["fixture.skill.frost"]),
            Enemy("final", "Test final enemy", "Final", 5),
            Enemy("threshold", "Test threshold enemy", "Threshold", 5),
            Enemy("chorus", "Test chorus", "Silence", 5),
            Enemy("page", "Test page", "Silence", 5),
            Enemy("rare-bound", "Test rare enemy", "Memory", 5, bound: ["fixture.room.sandbox"], rarity: "Rare"));

        context.ItemDefinitions.AddRange(
            Item("potion", "Test potion", "Common", "Consumable"),
            Item("ledger", "Test ledger", "Unique", "Relic", "PersistentMeta"),
            Item("lantern", "Test lantern", "Common", "Consumable"),
            Item("flask", "Test container", "Common", "Consumable", container: true),
            Item("chalk", "Test chalk", "Uncommon", "Equipment", "PersistentMeta",
                effects: """[{"kind":"StatBonus","statKind":"AttackPower","amount":2}]"""),
            Item("journal", "Test journal", "Rare", "Consumable"),
            Item("draft", "Test draft", "Common", "Consumable", status: "Draft"));

        context.NpcDefinitions.AddRange(
            Npc("room-bound", ["fixture.room.main-entry"]),
            Npc("unbound", []));
        context.PalaceLawDefinitions.Add(new PalaceLawDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = "fixture.law.silence", Name = "Test law", DisplayName = "Test law",
            Description = "Synthetic law", Version = "1.0", Status = "Active", Visibility = "Visible",
            ImpactDomainsJson = """["Combat"]""", CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
        });
        context.RoomBossDefinitions.Add(new RoomBossDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = "fixture.boss.threshold", DisplayName = "Test boss",
            Description = "Synthetic boss", Version = "1.0", Status = "Active", BaseDifficulty = 2,
            RoomType = "Threshold", TagsJson = """["boss"]""", CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
        });

        var entry = Room("main-entry");
        var first = Room("chain-head", strict: true);
        var middle = Room("chain-middle");
        var last = Room("chain-end");
        var sandbox = Room("sandbox", depth: 0);
        context.RoomDefinitions.AddRange(entry, first, middle, last, sandbox);
        await context.SaveChangesAsync(cancellationToken);

        var mainWorld = World("fixture-world", entry.Id);
        var sandboxWorld = World("fixture-sandbox", sandbox.Id);
        context.WorldDefinitions.AddRange(mainWorld, sandboxWorld);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var room in new[] { entry, first, middle, last }) room.WorldDefinitionId = mainWorld.Id;
        sandbox.WorldDefinitionId = sandboxWorld.Id;
        context.RoomReachability.AddRange(
            new RoomReachabilityEntity { FromRoomDefinitionId = first.Id, ToRoomDefinitionId = middle.Id },
            new RoomReachabilityEntity { FromRoomDefinitionId = middle.Id, ToRoomDefinitionId = last.Id });
        await context.SaveChangesAsync(cancellationToken);
    }

    public static async Task SeedValidationRowsAsync(CatalogDbContext context)
    {
        await SeedAsync(context);
        context.EnemyDefinitions.AddRange(Enumerable.Range(1, 5)
            .Select(i => Enemy($"extra-{i}", "Test enemy", "Silence", 5)));
        context.RoomDefinitions.Add(Room("extra"));
        context.RoomBossDefinitions.AddRange(Enumerable.Range(1, 2).Select(i => new RoomBossDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = $"fixture.boss.extra-{i}", DisplayName = "Test boss",
            Description = "Synthetic boss", Version = "1.0", Status = "Active", BaseDifficulty = 2,
            RoomType = "Silence", CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
        }));
        context.RoomTypeDefinitions.AddRange(Enumerable.Range(1, 3).Select(i => new RoomTypeDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = $"fixture.room-type.extra-{i}", DisplayName = "Test type",
            Description = "Synthetic room type", Theme = "Memory", DefaultRarity = "Common",
            Version = "1.0", Status = "Active"
        }));
        context.PalaceLawDefinitions.AddRange(Enumerable.Range(1, 4).Select(i => new PalaceLawDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = $"fixture.law.extra-{i}", Name = "Test law", DisplayName = "Test law",
            Description = "Synthetic law", Version = "1.0", Status = "Active", Visibility = "Visible",
            CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
        }));
        await context.SaveChangesAsync();
    }

    private static SkillDefinitionEntity Skill(string key, string name, string skillType, string target,
        string effectType, int power, SkillEffectSpec[]? effects = null, string status = "Active") => new()
    {
        Id = Guid.NewGuid(), Key = key, Name = name, DisplayName = name,
        Description = "Synthetic skill", Version = "1.0", Status = status, SkillType = skillType,
        TargetingType = target, TargetingMode = target, EffectType = effectType,
        BasePower = power, Power = power, EmotionalRegister = "neutral",
        EffectsJson = JsonSerializer.Serialize(effects ?? [], JsonOptions), CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };

    private static EnemyDefinitionEntity Enemy(string key, string name, string room, int maxRisk,
        string[]? tags = null, string[]? skills = null, string[]? bound = null, string rarity = "Common") => new()
    {
        Id = Guid.NewGuid(), Key = $"fixture.enemy.{key}", Name = name, DisplayName = name,
        Description = "Synthetic opponent", Version = "1.0", Status = "Active", Archetype = "Bruiser",
        Registre = "neutral", Rarity = rarity, MinRiskLevel = 1, MaxRiskLevel = maxRisk,
        BaseDifficulty = 2, MenaceLevel = 2, CompatibleRoomTypesJson = JsonSerializer.Serialize(new[] { room }),
        TagsJson = JsonSerializer.Serialize(tags ?? []), SkillKeysJson = JsonSerializer.Serialize(skills ?? []),
        BoundRoomKeysJson = JsonSerializer.Serialize(bound ?? []),
        StatBlock = new EnemyStatBlockEntity { Id = Guid.NewGuid(), MaxVitality = 10, Speed = 5, Movement = 4 },
        CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };

    private static ItemDefinitionEntity Item(string key, string name, string rarity, string category,
        string lifecycle = "RuntimeRunOnly", bool container = false, string? effects = null, string status = "Active") => new()
    {
        Id = Guid.NewGuid(), Key = $"fixture.item.{key}", Name = name, DisplayName = name,
        Description = "Synthetic item", Version = "1.0", Status = status, Category = category, FlavorTag = "Test",
        Rarity = rarity, Lifecycle = lifecycle, Duration = lifecycle == "PersistentMeta" ? "Permanent" : "RunOnly",
        IsContainer = container, ContainerCapacity = container ? 1 : null, EquipmentEffectsJson = effects,
        AllowedSlotsJson = category switch { "Relic" => """["Relic"]""", "Equipment" => """["Hand"]""", _ => "[]" },
        CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };

    private static NpcDefinitionEntity Npc(string key, string[] rooms) => new()
    {
        Id = Guid.NewGuid(), Key = $"fixture.npc.{key}", Name = "Test NPC", DisplayName = "Test NPC",
        Description = "Synthetic NPC", Version = "1.0", Status = "Active", EmotionalAffinity = "neutral",
        BoundRoomKeysJson = JsonSerializer.Serialize(rooms), CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };

    private static RoomDefinitionEntity Room(string key, bool strict = false, int? depth = null) => new()
    {
        Id = Guid.NewGuid(), Key = $"fixture.room.{key}", DisplayName = "Test room", Description = "Synthetic room",
        Version = "1.0", Status = "Active", Theme = "Memory", RoomFamily = "Threshold", RoomRarity = "Common",
        TriggersStrictChain = strict, MinDepth = depth, MaxDepth = depth, CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };

    private static WorldDefinitionEntity World(string key, Guid entry) => new()
    {
        Id = Guid.NewGuid(), Key = key, DisplayName = "Test world", EntryRoomDefinitionId = entry,
        Version = "1.0", Status = "Active", CreatedAtUtc = Epoch, UpdatedAtUtc = Epoch
    };
}
