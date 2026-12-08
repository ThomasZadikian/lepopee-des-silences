using System.Text.Json;
using Leds.Catalog.Application.Archetypes;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.Catalog.Infrastructure.Persistence;

/// <summary>The draft supports accounts and characters, but publishes no playable content.</summary>
public static class CatalogDraftBootstrap
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task EnsureCharacterArchetypeAsync(
        CatalogDbContext context, CancellationToken cancellationToken = default)
    {
        const string key = "archetype.porteur";
        if (await context.ArchetypeDefinitions.AnyAsync(archetype => archetype.Key == key, cancellationToken))
            return;

        var now = DateTime.UtcNow;
        var archetype = new ArchetypeDefinitionEntity
        {
            Id = Guid.NewGuid(),
            Key = key,
            DisplayName = "Le Porteur",
            Description = "Archétype de base, sans équipement ni compétence préattribués.",
            Version = "archetypes-draft-1.0.0",
            Status = "Active",
            BaseStatsJson = JsonSerializer.Serialize(new ArchetypeBaseStatsDto(
                MaxVitality: 100, AttackPower: 12, MagicAttack: 6, Defense: 6, MagicDefense: 3,
                StartingGuard: 0, Speed: 10, Initiative: 10, Focus: 0, Mana: 85, Charge: 0, Movement: 4), JsonOptions),
            ProficiencyTagsJson = "[]",
            StarterEquipmentJson = "[]",
            StarterKnownSkillsJson = "[]",
            StarterEquippedSkillsJson = "[]",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
        context.ArchetypeDefinitions.Add(archetype);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "IX_catalog_archetype_definitions_key"
        })
        {
            // Another Catalog instance bootstrapped the same key concurrently.
            context.Entry(archetype).State = EntityState.Detached;
        }
    }
}
