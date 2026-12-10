using System.Text.Json;
using Leds.Catalog.Domain.Items;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the initial Hall kit, independently of the retired loot catalogue.</summary>
public static class CatalogHallStarterEquipmentBootstrap
{
    private const string Prefix = "item.palace-starter.";

    private static readonly (string Slug, string Name, string Slot, string Stat, int Bonus, string Description)[] Kit =
    [
        ("casque", "Casque du Palais", "Head", "Defense", 1, "+1 de défense physique."),
        ("cou", "Cou du Palais", "Neck", "Focus", 1, "+1 de focus."),
        ("cape", "Cape du Palais", "Cape", "MagicDefense", 1, "+1 de défense magique."),
        ("brassards", "Brassards du Palais", "Wrist", "AttackPower", 1, "+1 d’attaque physique."),
        ("main", "Main du Palais", "Hand", "MagicAttack", 1, "+1 d’attaque magique."),
        ("jambiere", "Jambière du Palais", "Legs", "Evasion", 1, "+1 point d’esquive."),
        ("pied", "Pied du Palais", "Feet", "StartingGuard", 1, "+1 de garde initiale."),
        ("bague", "Bague du Palais", "Ring", "MaxVitality", 10, "+10 de vitalité maximale."),
        ("bijou", "Bijou du Palais", "Relic", "Mana", 10, "+10 de mana maximal."),
        ("epee", "Épée du Palais", "MainWeapon", "AttackPower", 5, "+5 d’attaque physique."),
        ("baton", "Bâton du Palais", "MainWeapon", "MagicAttack", 5, "+5 d’attaque magique."),
        ("livre", "Livre du Palais", "MainWeapon", "AttackPower", 5, "+5 d’attaque physique."),
        ("sceptre", "Sceptre du Palais", "MainWeapon", "MagicAttack", 5, "+5 d’attaque magique."),
    ];

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct)
    {
        var existing = await context.ItemDefinitions.Where(item => item.Key.StartsWith(Prefix))
            .ToDictionaryAsync(item => item.Key, ct);
        var now = DateTime.UtcNow;
        foreach (var piece in Kit)
        {
            var key = Prefix + piece.Slug;
            if (existing.ContainsKey(key))
                continue;

            context.ItemDefinitions.Add(new ItemDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = key, Name = piece.Name, DisplayName = piece.Name,
                Description = piece.Description, Version = "hall-starter-1", Status = "Active",
                Category = piece.Slot == "MainWeapon" ? "Weapon" : "Equipment",
                FlavorTag = "HallStarter", Rarity = "Common", UsageMode = "Equip",
                Lifecycle = "RuntimeRunOnly", StackPolicy = "None", MaxStack = 1,
                AllowedSlotsJson = JsonSerializer.Serialize(new[] { piece.Slot }),
                EquipmentEffectsJson = JsonSerializer.Serialize(new[]
                {
                    new ItemEquipmentEffect(ItemEquipmentEffectKind.StatBonus, piece.Stat, piece.Bonus)
                }),
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        await context.SaveChangesAsync(ct);
    }
}
