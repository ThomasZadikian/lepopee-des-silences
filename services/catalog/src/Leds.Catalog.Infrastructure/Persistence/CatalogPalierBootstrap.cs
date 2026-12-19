using System.Text.Json;
using Leds.Catalog.Domain.Skills;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Restores only the published Palier room and its ordinary bestiary.</summary>
public static class CatalogPalierBootstrap
{
    internal const string RoomKey = "room.palier";
    private const string Version = "palier-campaign-1.0.0";
    // Existing catalogue combat durations are authored in this fixed tick convention.
    private const int TicksPerTurn = 2500;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // Recovered from 319f7fad CatalogSeedRunner / CanonicalTacticalSkillContracts.
    // These are the previously authored effects, not the more ambitious paper proposals.
    private static readonly Resident[] Residents =
    [
        new("canon.enemy.copiste-aveugle", "Copiste Aveugle",
            "Un scribe voûté dont les yeux sont scellés de cire. Ses plumes copient les gestes sur un parchemin suspendu.",
            "Copistes", "Common", "Common", "Memoire", 46, 4, 5, 11, 9, 8, 8, 20, 3, 2, 6, 3,
            ["Memory"], ["bestiaire", "memoire", "copistes", "dot"],
            [
                new("dictee", "Dictée", "Réduit la défense magique de la cible de 4 pendant 2 tours.",
                    "Debuff", "SingleEnemy", "Debuff", "Memoire", 10, 0,
                    Effects: [new("StatModifier", null, -4, 2 * TicksPerTurn, Stat: "MagicDefense")]),
                // Keep the 15-turn historic duration; tuning this spell is a separate task.
                new("sursaut-memoriel", "Sursaut mémoriel", "Inflige des dégâts magiques, puis 11 dégâts par tour pendant 15 tours.",
                    "Damage", "SingleEnemy", "Damage", "Memoire", 20, 12,
                    Effects: [new("DamageOverTime", null, 11, 15 * TicksPerTurn, TickInterval: TicksPerTurn)]),
                new("lecture-des-silences", "Lecture des silences", "Inflige des dégâts magiques à une cible.",
                    "Damage", "SingleEnemy", "Damage", "Silence", 14, 15),
                new("plume-seche", "Plume sèche", "Inflige des dégâts physiques à une cible.",
                    "Damage", "SingleEnemy", "Damage", "Memoire", 0, 8, Category: "Physical"),
            ]),
        new("canon.enemy.page-inachevee", "Page Inachevée",
            "Une feuille déchirée et suspendue dans l’air. Le texte s’interrompt à mi-mot.",
            "Copistes", "Uncommon", "Uncommon", "Silence", 36, 3, 3, 10, 12, 12, 9, 22, 4, 2, 7, 4,
            ["Silence", "Memory"], ["bestiaire", "silence", "copistes", "control"],
            [
                new("silence", "Silence", "Applique Silence à une cible pendant 1 tour.",
                    "Debuff", "SingleEnemy", "Debuff", "Silence", 14, 0,
                    Effects: [new("Silence", null, 0, TicksPerTurn)]),
                new("phrase-inachevee", "Phrase inachevée", "Inflige des dégâts magiques à une cible.",
                    "Damage", "SingleEnemy", "Damage", "Silence", 10, 12),
                new("marge-blanche", "Marge blanche", "Réduit le Focus de la cible de 3 pendant 2 tours.",
                    "Debuff", "SingleEnemy", "Debuff", "Deni", 8, 0,
                    Effects: [new("StatModifier", null, -3, 2 * TicksPerTurn, Stat: "Focus")]),
                new("repli-de-papier", "Repli de papier", "Confère 8 points de garde.",
                    "Buff", "Self", "Guard", "Silence", 0, 8, Category: "Physical", Range: 0, LineOfSight: false),
            ]),
        new("canon.enemy.echo-politesse", "Écho de Politesse",
            "Une brume en forme de courbette qui se redresse dans le dos de ceux qu’elle salue.",
            "Veilleurs du Seuil", "Common", "Uncommon", "Silence", 38, 3, 4, 10, 11, 11, 7, 16, 3, 1, 5, 3,
            ["Memory", "Silence"], ["bestiaire", "silence", "veilleurs-du-seuil"],
            [
                new("brume", "Brume", "Réduit le Focus des adversaires de 4 pendant 3 tours.",
                    "Debuff", "AllEnemies", "Debuff", "Silence", 7, 0, Range: 3, Shape: "Diamond",
                    Effects: [new("StatModifier", null, -4, 3 * TicksPerTurn, Stat: "Focus")]),
                new("formule-creuse", "Formule creuse", "Inflige des dégâts magiques à une cible.",
                    "Damage", "SingleEnemy", "Damage", "Deni", 9, 13),
                new("courbette-inversee", "Courbette inversée", "Réduit de 30 % les dégâts magiques subis pendant 2 tours.",
                    "Buff", "Self", "Buff", "Deni", 11, 0, Range: 0, LineOfSight: false,
                    Effects: [new("StatModifier", null, 30, 2 * TicksPerTurn, Stat: "MagicDamageReduction")]),
                new("se-taire", "Se taire", "Applique Silence aux adversaires.",
                    "Silence", "AllEnemies", "Status", "Silence", 0, 0, Range: 3, Shape: "Diamond",
                    Effects: [new("Silence", null, 0, 3)]),
            ]),
    ];

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct = default)
    {
        var world = await context.WorldDefinitions.SingleAsync(row => row.Key == CatalogHallCombatLoopBootstrap.WorldKey, ct);
        var now = DateTime.UtcNow;
        var palier = await context.RoomDefinitions.SingleOrDefaultAsync(row => row.Key == RoomKey, ct);
        if (palier is null)
        {
            palier = new RoomDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = RoomKey, DisplayName = "Palier",
                Description = "Huit marches séparent le Hall du Palier. Au fond des archives, le Tome Ouvert s’écrit seul.",
                RoomFamily = "Palais intérieur", RoomRarity = "Rare", Theme = "Memory",
                MinDepth = 1, MaxDepth = int.MaxValue, BaseWeight = 1, ReachabilityMode = "Explicit",
                WorldDefinitionId = world.Id, Version = Version, Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now,
            };
            context.RoomDefinitions.Add(palier);
        }
        else if (palier.Version == Version && palier.MaxDepth == 9)
        {
            // Keep the published Hall → Palier route available after the first floor.
            palier.MaxDepth = int.MaxValue;
            palier.UpdatedAtUtc = now;
        }

        var hallId = world.EntryRoomDefinitionId;
        if (!await context.RoomReachability.AnyAsync(link =>
            link.FromRoomDefinitionId == hallId && link.ToRoomDefinitionId == palier.Id, ct))
            context.RoomReachability.Add(new RoomReachabilityEntity
            {
                FromRoomDefinitionId = hallId, ToRoomDefinitionId = palier.Id, ToRoomDefinition = palier,
            });

        foreach (var resident in Residents)
        {
            foreach (var technique in resident.Skills)
            {
                var key = technique.Key;
                if (await context.SkillDefinitions.AnyAsync(row => row.Key == key, ct))
                    continue;

                context.SkillDefinitions.Add(new SkillDefinitionEntity
                {
                    Id = Guid.NewGuid(), Key = key, Name = technique.Name, DisplayName = technique.Name,
                    Description = technique.Description, Version = Version, Status = "Active", Audience = "Enemy",
                    SkillType = technique.Kind, TargetingType = technique.Target, TargetingMode = technique.Target,
                    EffectType = technique.Effect, Category = technique.Category, CostType = technique.Mana == 0 ? "None" : "Mana",
                    ManaCost = technique.Mana, Power = technique.Power, BasePower = technique.Power,
                    TacticalRange = technique.Range, TacticalAreaShape = technique.Shape, RequiresLineOfSight = technique.LineOfSight,
                    EmotionalRegister = technique.Register.ToLowerInvariant(), EffectsJson = JsonSerializer.Serialize(technique.Effects ?? [], JsonOptions),
                    CreatedAtUtc = now, UpdatedAtUtc = now,
                });
            }

            var existing = await context.EnemyDefinitions.SingleOrDefaultAsync(row => row.Key == resident.Key, ct);
            if (existing is not null)
            {
                BindResident(existing);
                continue;
            }

            var enemy = new EnemyDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = resident.Key, Name = resident.Name, DisplayName = resident.Name,
                Description = resident.Description, Version = Version, Status = "Active",
                Archetype = "Disruptor", Role = "Disruptor", Family = resident.Family,
                Rank = resident.Rank, Rarity = resident.Rarity, Registre = resident.Register.ToLowerInvariant(),
                MenaceLevel = resident.Menace, BaseDifficulty = 1, MinRiskLevel = 1, MaxRiskLevel = resident.MaxRisk,
                MinDepth = resident.MinDepth, MaxDepth = resident.MaxDepth,
                BoundRoomKeysJson = JsonSerializer.Serialize(new[] { RoomKey }),
                CompatibleRoomTypesJson = JsonSerializer.Serialize(resident.RoomTypes),
                TagsJson = JsonSerializer.Serialize(resident.Tags),
                SkillKeysJson = JsonSerializer.Serialize(resident.Skills.Select(technique => technique.Key)),
                CreatedAtUtc = now, UpdatedAtUtc = now,
            };
            enemy.StatBlock = new EnemyStatBlockEntity
            {
                Id = Guid.NewGuid(), EnemyDefinitionId = enemy.Id, MaxVitality = resident.Vitality,
                AttackPower = resident.Attack, Defense = resident.Defense, MagicAttack = resident.MagicAttack,
                MagicDefense = resident.MagicDefense, Speed = resident.Speed, Initiative = resident.Speed,
                Focus = resident.Focus, Mana = resident.Mana,
            };
            foreach (var technique in resident.Skills)
                enemy.SkillLinks.Add(new EnemySkillLinkEntity { EnemyDefinitionId = enemy.Id, SkillDefinitionKey = technique.Key });
            context.EnemyDefinitions.Add(enemy);
        }

        // Reuse the Hall's current Porteur de Plateau definition; no second kit or enemy.
        var server = await context.EnemyDefinitions.SingleOrDefaultAsync(
            row => row.Key == "canon.enemy.porteur-plateau", ct);
        if (server is not null)
            BindResident(server);

        // The Tome and the two future destinations are visual anchors only until
        // the authored boss and next rooms have their own playable definitions.
        await context.SaveChangesAsync(ct);
    }

    private static void BindResident(EnemyDefinitionEntity enemy)
    {
        var keys = JsonSerializer.Deserialize<string[]>(enemy.BoundRoomKeysJson) ?? [];
        if (!keys.Contains(RoomKey, StringComparer.OrdinalIgnoreCase))
            enemy.BoundRoomKeysJson = JsonSerializer.Serialize(keys.Append(RoomKey));
    }

    private sealed record Resident(string Key, string Name, string Description, string Family, string Rank,
        string Rarity, string Register, int Vitality, int Attack, int Defense, int MagicAttack, int MagicDefense,
        int Speed, int Focus, int Mana, int Menace, int MinDepth, int MaxDepth, int MaxRisk,
        string[] RoomTypes, string[] Tags, Technique[] Skills);

    private sealed record Technique(string Suffix, string Name, string Description, string Kind, string Target,
        string Effect, string Register, int Mana, int Power, string Category = "Magic", int Range = 4,
        string Shape = "Single", bool LineOfSight = true, SkillEffectSpec[]? Effects = null)
    {
        public string Key => $"canon.skill.{Suffix}";
    }
}
