using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.Catalog.Domain.Npcs;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>Minimal Hall starter roster. This does not publish recruitment events or grant permanent companions.</summary>
internal static class CatalogHallStartingPartyBootstrap
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    internal static async Task ApplyAsync(CatalogDbContext context, CancellationToken ct)
    {
        var starters = new[]
        {
            ("mina", "Mina", "Folie", new CompanionKitSpec(85, 13, 7, 0, 13, 13, 5, 85, 0, [], 9, 8)),
            ("thomas", "Thomas", "Silence", new CompanionKitSpec(110, 12, 12, 3, 8, 8, 2, 65, 0, [], 7, 10)),
            ("mane", "Mané", "Rupture", new CompanionKitSpec(80, 10, 7, 0, 12, 12, 6, 100, 0, [], 15, 11)),
        };
        var version = "hall-starter-1";
        var starterKeys = starters.Select(starter => $"npc.hall-starter-{starter.Item1}").ToArray();
        var existing = await context.NpcDefinitions.Where(npc => starterKeys.Contains(npc.Key))
            .Select(npc => npc.Key).ToListAsync(ct);
        var now = DateTime.UtcNow;
        foreach (var (slug, name, register, stats) in starters)
        {
            var key = $"npc.hall-starter-{slug}";
            if (existing.Contains(key, StringComparer.Ordinal))
                continue;
            var kit = new NpcOffering("hall-starter", NpcOfferingKind.Companion, $"character.{slug}", 1, false, [], stats);
            context.NpcDefinitions.Add(new NpcDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = key, Name = name, DisplayName = name,
                Description = "Membre de l’équipe de départ du Hall.",
                EmotionalAffinity = register, Status = "Active", Version = version,
                TagsJson = """["hall-starter-only"]""",
                OfferingsJson = JsonSerializer.Serialize(new[] { kit }, JsonOptions),
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        await context.SaveChangesAsync(ct);
    }
}
