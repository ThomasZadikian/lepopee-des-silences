using System.Text.Json;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the authored Watcher only, without reseeding the historical bestiary.</summary>
public static class CatalogHallWatcherBootstrap
{
    private const string EnemyKey = "canon.enemy.veilleur-tapis";
    private const string Version = "hall-watcher-1.0.0";
    private static readonly (string Key, string Name, string Description, string Kind, string Target, string Effect,
        string Category, int Power, int Mana, int Cooldown, bool Ultimate)[] Techniques =
    [
        ("ward", "Regard protecteur", "Partage les dégâts d’un allié pendant trois tours.", "Buff", "SingleAlly", "WatcherWard", "Magic", 0, 15, 1, false),
        ("attack", "Frappe du Veilleur", "Frappe physique de Déni.", "Damage", "SingleEnemy", "Damage", "Physical", 14, 0, 0, false),
        ("inquisition", "Inquisition", "Frappe de Déni. Réappliquer la marque en renouvelle la durée.", "Damage", "SingleEnemy", "Damage", "Physical", 17, 15, 1, false),
        ("vigil", "Veille éternelle", "Le Veilleur s’expose et protège ses alliés s’il tombe sous cet effet.", "Buff", "Self", "WatcherVigil", "Magic", 0, 0, 3, false),
        ("sight", "Regard clairvoyant", "Révèle les faiblesses d’une cible : +4 % de dégâts subis et −10 % de vitesse pendant trois tours.", "Debuff", "SingleEnemy", "WatcherSight", "Magic", 0, 12, 2, false),
        ("lantern", "Lanterne du Veilleur", "Projette une flamme bleue de Déni. Elle brûle la cible pendant cinq tours.", "Damage", "SingleEnemy", "Damage", "Magic", 22, 20, 4, true),
    ];

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        foreach (var technique in Techniques)
        {
            var key = $"skill.hall.watcher.{technique.Key}";
            var skill = await context.SkillDefinitions.SingleOrDefaultAsync(s => s.Key == key, ct);
            if (skill?.Version == Version) continue;
            if (skill is null)
            {
                skill = new SkillDefinitionEntity { Id = Guid.NewGuid(), Key = key, CreatedAtUtc = now };
                context.SkillDefinitions.Add(skill);
            }
            skill.Name = skill.DisplayName = technique.Name;
            skill.Description = technique.Description;
            skill.Version = Version;
            skill.Status = "Active";
            skill.Audience = "Enemy";
            skill.SkillType = technique.Kind;
            skill.TargetingType = skill.TargetingMode = technique.Target;
            skill.EffectType = technique.Effect;
            skill.Category = technique.Category;
            skill.Power = skill.BasePower = technique.Power;
            skill.CostType = technique.Mana == 0 ? "None" : "Mana";
            skill.CostAmount = skill.ManaCost = technique.Mana;
            skill.Cooldown = technique.Cooldown;
            skill.TacticalRange = technique.Category == "Magic" ? 4 : 1;
            skill.TacticalAreaShape = "Single";
            skill.IsUltimate = technique.Ultimate;
            skill.EmotionalRegister = "Deni";
            skill.UpdatedAtUtc = now;
        }

        var enemy = await context.EnemyDefinitions.Include(e => e.StatBlock)
            .SingleOrDefaultAsync(e => e.Key == EnemyKey, ct);
        if (enemy?.Version != Version)
        {
            if (enemy is null)
            {
                enemy = new EnemyDefinitionEntity { Key = EnemyKey, Id = Guid.NewGuid(), CreatedAtUtc = now };
                context.EnemyDefinitions.Add(enemy);
            }
            enemy.Name = enemy.DisplayName = "Le Veilleur";
            enemy.Description = "Gardien encapuchonné du Hall qui protège les autres résidents.";
            enemy.Version = Version;
            enemy.Status = "Active";
            enemy.Archetype = enemy.Role = "Guard";
            enemy.Rank = enemy.Rarity = "Common";
            enemy.IsBoss = enemy.IsElite = false;
            enemy.Registre = "Deni";
            enemy.TagsJson = "[\"hall\",\"unique-escort\"]";
            enemy.CompatibleRoomTypesJson = "[\"Threshold\"]";
            enemy.BoundRoomKeysJson = "[\"room.halldentree\"]";
            enemy.SkillKeysJson = JsonSerializer.Serialize(Techniques.Select(s => $"skill.hall.watcher.{s.Key}"));
            enemy.BaseDifficulty = 2;
            enemy.BaseWeight = enemy.EncounterWeight = 1;
            enemy.MinRiskLevel = 1;
            enemy.MaxRiskLevel = 5;
            enemy.UpdatedAtUtc = now;
            var stats = enemy.StatBlock ??= new EnemyStatBlockEntity { Id = Guid.NewGuid(), EnemyDefinitionId = enemy.Id };
            stats.MaxVitality = 90;
            stats.AttackPower = 12;
            stats.Defense = 12;
            stats.MagicAttack = 10;
            stats.MagicDefense = 16;
            stats.Speed = stats.Initiative = 9;
            stats.Focus = 4;
            stats.Mana = 60;
            stats.Movement = 4;
            stats.StartingGuard = stats.Charge = 0;
        }
        await context.SaveChangesAsync(ct);
    }
}
