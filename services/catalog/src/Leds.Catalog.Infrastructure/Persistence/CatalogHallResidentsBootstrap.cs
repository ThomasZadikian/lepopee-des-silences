using System.Text.Json;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the two ordinary residents needed by the Hall's combat-only stage.</summary>
internal static class CatalogHallResidentsBootstrap
{
    private const string Version = "hall-campaign-1.0.0";
    private const string ResidentTag = "hall-campaign";
    private static readonly Resident[] Residents =
    [
        new("canon.enemy.porteur-plateau", "Porteur de Plateau",
            "Un serveur rapide qui projette son plateau depuis le milieu du Hall.", "Skirmisher", "Rupture",
            75, 16, 9, 7, 8, 15, 6, 48, 0,
            [
                new("skill.hall.plateau.service", "Service rapide", "Projette le plateau sur un héros de n’importe quel rang.", 16, 8, 0),
                new("skill.hall.plateau.step", "Pas glissé", "Change de rang.", 0, 6, 2, "Buff", "Self", "PlateauStep", Range: 1),
                new("skill.hall.plateau.revers", "Revers de plateau", "Frappe de mêlée et retire jusqu’à 6 points de garde.", 20, 12, 2, Range: 1),
                new("skill.hall.plateau.renverse", "Plateau renversé", "Frappe un rang adverse et applique Retard.", 12, 12, 3, Shape: "Cross"),
                new("skill.hall.plateau.grand-service", "Grand service", "Le plateau peut ricocher vers un autre rang.", 22, 18, 4, Ultimate: true),
            ]),
        new("canon.enemy.sentinelle-seuil", "Sentinelle du Seuil",
            "Une garde d’avant qui marque un rang avant de le frapper.", "Guard", "Effroi",
            105, 13, 15, 9, 10, 7, 2, 65, 6,
            [
                new("skill.hall.sentinel.seal", "Sceau du Seuil", "Annonce un rang, frappé au prochain tour de la Sentinelle.",
                    0, 12, 1, "Support", Effect: "SentinelPrepareSeal", Category: "Magic"),
                new("skill.hall.sentinel.assise", "Assise de pierre", "Gagne 8 garde si la garde est à zéro.",
                    8, 10, 2, "Guard", "Self", "Guard", Range: 1),
                new("skill.hall.sentinel.wave", "Onde d’arrêt", "Frappe magique qui ralentit la cible.", 9, 12, 2, Category: "Magic"),
                new("skill.hall.sentinel.lintel", "Frappe de linteau", "Frappe physique de mêlée.", 17, 12, 2, Range: 1),
                new("skill.hall.sentinel.gate", "Dernière Porte", "Annonce deux rangs, frappés au prochain tour.",
                    0, 24, 4, "Support", Effect: "SentinelPrepareSeal", Category: "Magic", Ultimate: true),
            ]),
        new("canon.enemy.majordome", "Le Majordome",
            "Un majordome en haut-de-forme qui galvanise et appelle les serveurs du Hall.", "Support", "Deni",
            145, 19, 17, 16, 19, 9, 5, 125, 10,
            [
                new("skill.hall.butler.bow", "Révérence", "Rend 5 % des PV max au groupe et augmente ses dégâts de 15 % pendant 3 tours.",
                    0, 15, 4, "Support", "Self", "ButlerBow", Category: "Magic"),
                new("skill.hall.butler.bow-fear", "Révérence", "Rend 5 % des PV max au groupe, augmente ses dégâts de 15 % pendant 3 tours et frappe tous les héros. Puissance : 8.",
                    8, 15, 4, "Damage", "Self", "ButlerBow", Category: "Magic", Register: "Effroi"),
                new("skill.hall.butler.call", "Appel du Hall", "Invoque jusqu’à deux Porteurs de Plateau communs, dans les places libres.",
                    0, 0, 4, "Support", "Self", "ButlerCall", Category: "Magic"),
                new("skill.hall.butler.tea", "Un peu de thé ?", "Soigne un allié de 25 % de ses PV max et lui donne +10 % d’attaque, ou frappe un héros et lui fait subir +10 % de dégâts. Bonus et malus : 3 tours.",
                    25, 25, 5, "Support", "AllyOrEnemy", "ButlerTea", Category: "Magic"),
            ]),
    ];

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        foreach (var resident in Residents)
        {
            foreach (var technique in resident.Skills)
            {
                var skill = await context.SkillDefinitions.SingleOrDefaultAsync(row => row.Key == technique.Key, ct);
                var skillVersion = technique.Key == "skill.hall.butler.bow-fear" ? "hall-campaign-1.0.1" : Version;
                if (skill?.Version == skillVersion) continue;
                if (skill is null)
                {
                    skill = new SkillDefinitionEntity { Id = Guid.NewGuid(), Key = technique.Key, CreatedAtUtc = now };
                    context.SkillDefinitions.Add(skill);
                }

                skill.Name = skill.DisplayName = technique.Name;
                skill.Description = technique.Description;
                skill.Version = skillVersion;
                skill.Status = "Active";
                skill.Audience = "Enemy";
                skill.SkillType = technique.Kind;
                skill.TargetingType = skill.TargetingMode = technique.Target;
                skill.EffectType = technique.Effect;
                skill.Category = technique.Category;
                skill.BasePower = skill.Power = technique.Power;
                skill.ManaCost = skill.CostAmount = technique.Mana;
                skill.CostType = "Mana";
                skill.Cooldown = technique.Cooldown;
                skill.TacticalRange = technique.Range;
                skill.TacticalAreaShape = technique.Shape;
                skill.IsUltimate = technique.Ultimate;
                skill.EmotionalRegister = technique.Register ?? resident.Register;
                skill.UpdatedAtUtc = now;
            }

            var enemy = await context.EnemyDefinitions.Include(row => row.StatBlock)
                .SingleOrDefaultAsync(row => row.Key == resident.Key, ct);
            if (enemy?.Version == Version) continue;
            if (enemy is null)
            {
                enemy = new EnemyDefinitionEntity { Id = Guid.NewGuid(), Key = resident.Key, CreatedAtUtc = now };
                context.EnemyDefinitions.Add(enemy);
            }

            enemy.Name = enemy.DisplayName = resident.Name;
            enemy.Description = resident.Description;
            enemy.Version = Version;
            enemy.Status = "Active";
            enemy.Archetype = enemy.Role = resident.Archetype;
            enemy.Family = null;
            enemy.Rank = enemy.Rarity = resident.Key == "canon.enemy.majordome" ? "Rare" : "Common";
            enemy.IsBoss = enemy.IsElite = false;
            enemy.Registre = resident.Register;
            enemy.TagsJson = JsonSerializer.Serialize(new[] { "hall", ResidentTag });
            enemy.CompatibleRoomTypesJson = "[\"Threshold\"]";
            enemy.BoundRoomKeysJson = JsonSerializer.Serialize(new[] { CatalogHallCombatLoopBootstrap.HallKey });
            enemy.SkillKeysJson = JsonSerializer.Serialize(resident.Skills.Select(skill => skill.Key));
            enemy.BaseDifficulty = 2;
            enemy.BaseWeight = enemy.EncounterWeight = 1;
            enemy.MinRiskLevel = 1;
            enemy.MaxRiskLevel = 5;
            enemy.UpdatedAtUtc = now;

            var stats = enemy.StatBlock ??= new EnemyStatBlockEntity { Id = Guid.NewGuid(), EnemyDefinitionId = enemy.Id };
            stats.MaxVitality = resident.Vitality;
            stats.AttackPower = resident.Attack;
            stats.Defense = resident.Defense;
            stats.MagicAttack = resident.MagicAttack;
            stats.MagicDefense = resident.MagicDefense;
            stats.Speed = stats.Initiative = resident.Speed;
            stats.Focus = resident.Focus;
            stats.Mana = resident.Mana;
            stats.StartingGuard = resident.Guard;
            stats.Charge = 0;
            stats.Movement = 4;
        }
        await context.SaveChangesAsync(ct);
    }

    private sealed record Resident(string Key, string Name, string Description, string Archetype, string Register,
        int Vitality, int Attack, int Defense, int MagicAttack, int MagicDefense, int Speed, int Focus, int Mana, int Guard,
        Technique[] Skills);

    private sealed record Technique(string Key, string Name, string Description, int Power, int Mana, int Cooldown,
        string Kind = "Damage", string Target = "SingleEnemy", string Effect = "Damage", string Category = "Physical",
        int Range = 4, string Shape = "Single", bool Ultimate = false, string? Register = null);
}
