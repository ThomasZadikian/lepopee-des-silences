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

    private static readonly string[] Rarities = ["Common", "Uncommon", "Rare", "Epic", "Legendary"];
    private static readonly int[] PieceBonuses = [1, 3, 6, 10, 15];
    private static readonly int[] WeaponBonuses = [5, 10, 15, 20, 30];
    private const string UpgradeMaterialKey = "item.palace-forge-shard";
    private const int UpgradeMaterialStack = 100;
    private const string UpgradeMaterialDescription =
        "Améliore d’un cran une pièce du Palais équipée. À utiliser dans Tenue permanente, entre deux combats.";

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct)
    {
        var existing = (await context.ItemDefinitions
            .Where(item => item.Key.StartsWith(Prefix))
            .Select(item => item.Key).ToArrayAsync(ct)).ToHashSet(StringComparer.Ordinal);
        var now = DateTime.UtcNow;
        foreach (var piece in Kit)
        {
            for (var tier = 0; tier < Rarities.Length; tier++)
            {
                var rarity = Rarities[tier];
                var key = Prefix + piece.Slug + (tier == 0 ? "" : "." + rarity.ToLowerInvariant());
                if (existing.Contains(key))
                    continue;

                var bonus = piece.Slot == "MainWeapon" ? WeaponBonuses[tier]
                    : piece.Stat == "Evasion" ? tier + 1
                    : piece.Bonus + PieceBonuses[tier] - 1;
                var description = piece.Description.Replace($"+{piece.Bonus}", $"+{bonus}", StringComparison.Ordinal);
                if (piece.Stat == "Evasion" && bonus > 1)
                    description = description.Replace(" point ", " points ", StringComparison.Ordinal);
                context.ItemDefinitions.Add(new ItemDefinitionEntity
                {
                    Id = Guid.NewGuid(), Key = key, Name = piece.Name, DisplayName = piece.Name,
                    Description = description,
                    Version = "hall-starter-1", Status = "Active",
                    Category = piece.Slot == "MainWeapon" ? "Weapon" : "Equipment",
                    FlavorTag = "HallStarter", Rarity = rarity, UsageMode = "Equip",
                    Lifecycle = "RuntimeRunOnly", StackPolicy = "None", MaxStack = 1,
                    AllowedSlotsJson = JsonSerializer.Serialize(new[] { piece.Slot }),
                    EquipmentEffectsJson = JsonSerializer.Serialize(new[]
                    {
                        new ItemEquipmentEffect(ItemEquipmentEffectKind.StatBonus, piece.Stat, bonus)
                    }),
                    CreatedAtUtc = now, UpdatedAtUtc = now
                });
            }
        }
        var existingShard = await context.ItemDefinitions.SingleOrDefaultAsync(item => item.Key == UpgradeMaterialKey, ct);
        if (existingShard is null)
        {
            context.ItemDefinitions.Add(new ItemDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = UpgradeMaterialKey, Name = "Éclat de forge du Palais",
                DisplayName = "Éclat de forge du Palais", Description = UpgradeMaterialDescription,
                Version = "hall-starter-1", Status = "Active", Category = "Consumable",
                FlavorTag = "HallUpgrade", Rarity = "Common", UsageMode = "NotUsable",
                Lifecycle = "RuntimeRunOnly", StackPolicy = "Additive", MaxStack = UpgradeMaterialStack,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        else if (existingShard.MaxStack != UpgradeMaterialStack || existingShard.Description != UpgradeMaterialDescription)
        {
            // Update this one canonical definition in place. Never purge older stored content.
            existingShard.MaxStack = UpgradeMaterialStack;
            existingShard.Description = UpgradeMaterialDescription;
            existingShard.UpdatedAtUtc = now;
        }
        const string teaKey = "item.hall.butler-tea";
        if (!await context.ItemDefinitions.AnyAsync(item => item.Key == teaKey, ct))
            context.ItemDefinitions.Add(new ItemDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = teaKey, Name = "Reste de thé", DisplayName = "Reste de thé",
                Description = "Rend 35 % des PV maximum et 35 % du mana maximum à chaque allié vivant. Disparaît à la fin de la traversée.",
                Version = "hall-butler-1", Status = "Active", Category = "Consumable",
                Rarity = "Rare", UsageMode = "Both", Lifecycle = "RuntimeRunOnly", StackPolicy = "Additive",
                MaxStack = 20, IsUsableInCombat = true, IsUsableOutsideCombat = true,
                EffectRunType = "HealAndManaRestorePercent", EffectValue = 35, TacticalRange = 4,
                TacticalAreaShape = "Map", SelectionGroup = "HallButlerExclusive",
                CreatedAtUtc = now, UpdatedAtUtc = now,
            });
        await context.SaveChangesAsync(ct);
    }
}
