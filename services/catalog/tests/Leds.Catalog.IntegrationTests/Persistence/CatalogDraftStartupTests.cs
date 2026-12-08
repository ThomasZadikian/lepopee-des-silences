using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Leds.Catalog.IntegrationTests.Persistence;

[Collection("CatalogPostgres")]
public sealed class CatalogDraftStartupTests(CatalogPostgresFixture database)
{
    [Fact]
    public async Task Fresh_draft_starts_without_items_or_skills_even_when_old_auto_seed_setting_exists()
    {
        var (context, connectionString) = database.CreateContext();
        await using var catalog = context;
        var packDirectory = Directory.CreateTempSubdirectory("catalog-draft-packs");
        try
        {
            await File.WriteAllTextAsync(Path.Combine(packDirectory.FullName, "old-pack.json"), """
                { "npcs": [
                    { "key": "fixture.old-npc", "name": "Old NPC", "version": "1.0", "emotionalAffinity": "neutral" }
                ] }
                """);
            using var root = new WebApplicationFactory<Program>();
            using var api = root.WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:CatalogDb"] = connectionString,
                        ["CatalogSeed:ApplyOnStartup"] = "true",
                        ["CatalogSeed:ContentPath"] = packDirectory.FullName,
                        ["CatalogContent:RunsEnabled"] = "false"
                    }));
            });
            using var client = api.CreateClient();

            var health = await client.GetAsync("/health/live");
            health.StatusCode.Should().Be(HttpStatusCode.OK);

            foreach (var endpoint in new[] { "item-definitions", "skill-definitions", "enemy-definitions", "npc-definitions", "room-definitions", "worlds" })
            {
                var result = await client.GetFromJsonAsync<JsonElement>($"/api/v2/catalog/{endpoint}");
                result.GetProperty("definitions").GetArrayLength().Should().Be(0);
            }

            var archetype = await catalog.ArchetypeDefinitions.AsNoTracking().SingleAsync();
            archetype.Key.Should().Be("archetype.porteur");
            archetype.StarterEquipmentJson.Should().Be("[]");
            archetype.StarterKnownSkillsJson.Should().Be("[]");
            archetype.StarterEquippedSkillsJson.Should().Be("[]");
            (await catalog.RewardTemplates.AnyAsync()).Should().BeFalse();
            (await catalog.EnemyLootTables.AnyAsync()).Should().BeFalse();
            (await catalog.GenericLootPools.AnyAsync()).Should().BeFalse();
        }
        finally
        {
            packDirectory.Delete(recursive: true);
        }
    }
}
