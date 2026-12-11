using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Publishes the initial room-scoped campaign pool, independently of the entry room.</summary>
public static class CatalogCampaignLawsBootstrap
{
    private const string Version = "campaign-laws-1";
    private const string Duration = "UntilRoomEnds";

    private sealed record Law(string Key, string Name, string Description, string Effect, int Value = 1);

    private static readonly Law[] Laws =
    [
        new("law.duel", "Loi du Duel",
            "Pour les deux camps : les techniques de dégâts gagnent 20 % de puissance en monocible et en perdent 20 % si elles visent tout un camp. L’attaque de base est inchangée.",
            "EnableDuelDamageAsymmetry"),
        new("law.curee", "Loi de la Curée",
            "Pour les deux camps : une technique inflige 15 % de dégâts supplémentaires à une cible qui est déjà sous 25 % de ses PV maximum. L’attaque de base est inchangée.",
            "EnableLowHpDamageAmplification"),
        new("law.ecriture", "Loi de l’Écriture",
            "Pour les deux camps : les dégâts sur la durée à durée limitée appliqués par les techniques durent deux tours de plus.",
            "EnableDotDurationExtension", 2),
        new("law.sablier", "Loi du Sablier renversé",
            "Au début de chaque combat, les vitesses de départ des deux camps sont inversées : les plus lents jouent en premier.",
            "EnableTurnOrderReverse"),
    ];

    public static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct = default)
    {
        var keys = Laws.Select(law => law.Key).ToArray();
        var existing = await context.PalaceLawDefinitions.Where(law => keys.Contains(law.Key))
            .Select(law => law.Key).ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var law in Laws.Where(law => !existing.Contains(law.Key)))
        {
            var effects = new EffectSetEntity
            {
                Id = Guid.NewGuid(), Key = $"{law.Key}.campaign-effects", DisplayName = law.Name,
                Version = Version, Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now,
                Effects =
                [
                    new EffectDefinitionEntity
                    {
                        Id = Guid.NewGuid(), EffectType = law.Effect, TargetScope = "Run",
                        Value = law.Value, ValueMode = "Flat", Duration = Duration, StackPolicy = "Additive"
                    }
                ],
            };

            context.PalaceLawDefinitions.Add(new PalaceLawDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = law.Key, Name = law.Name, DisplayName = law.Name,
                Description = law.Description, Version = Version, Status = "Active",
                Visibility = "Visible", Scope = "Room", Duration = Duration,
                ImpactDomainsJson = """["Combat"]""", Polarity = "DoubleTranchant",
                EffectSet = effects, CreatedAtUtc = now, UpdatedAtUtc = now,
            });
        }

        await context.SaveChangesAsync(ct);
    }
}
