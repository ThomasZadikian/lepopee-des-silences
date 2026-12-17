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
            ("thomas", "Thomas", "Silence", new CompanionKitSpec(110, 15, 12, 3, 8, 8, 2, 65, 0, [], 12, 10)),
            ("mane", "Mané", "Rupture", new CompanionKitSpec(80, 10, 7, 0, 12, 12, 6, 100, 0, [], 15, 11)),
        };
        const string originalVersion = "hall-starter-1";
        const string thomasVersion = "hall-starter-2";
        var starterKeys = starters.Select(starter => $"npc.hall-starter-{starter.Item1}").ToArray();
        var existing = await context.NpcDefinitions.Where(npc => starterKeys.Contains(npc.Key))
            .ToDictionaryAsync(npc => npc.Key, StringComparer.Ordinal, ct);
        var now = DateTime.UtcNow;
        foreach (var (slug, name, register, stats) in starters)
        {
            var key = $"npc.hall-starter-{slug}";
            var version = slug == "thomas" ? thomasVersion : originalVersion;
            var kit = new NpcOffering("hall-starter", NpcOfferingKind.Companion, $"character.{slug}", 1, false, [], stats);
            var offerings = JsonSerializer.Serialize(new[] { kit }, JsonOptions);
            if (existing.TryGetValue(key, out var saved))
            {
                if (slug == "thomas" && saved.Version == originalVersion)
                {
                    saved.OfferingsJson = offerings;
                    saved.Version = version;
                    saved.UpdatedAtUtc = now;
                }
                continue;
            }
            context.NpcDefinitions.Add(new NpcDefinitionEntity
            {
                Id = Guid.NewGuid(), Key = key, Name = name, DisplayName = name,
                Description = "Membre de l’équipe de départ du Hall.",
                EmotionalAffinity = register, Status = "Active", Version = version,
                TagsJson = """["hall-starter-only"]""",
                OfferingsJson = offerings,
                CreatedAtUtc = now, UpdatedAtUtc = now
            });
        }
        await context.SaveChangesAsync(ct);
    }
}
