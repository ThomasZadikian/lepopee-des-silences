using FluentAssertions;
using Leds.Catalog.Infrastructure.Persistence;
using Leds.Catalog.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.IntegrationTests.Persistence;

[Collection("CatalogPostgres")]
public sealed class CatalogCampaignLawsBootstrapTests(CatalogPostgresFixture fixture)
{
    [Theory]
    [InlineData("campaign-laws-1")]
    [InlineData("campaign-laws-2")]
    [InlineData("compendium-1.0.0")]
    public async Task UpgradingAnExistingLawInsertsItsNewEffectsAndPreservesTheOldSet(string version)
    {
        var (seedContext, connectionString) = fixture.CreateContext();
        var now = DateTime.UtcNow;
        var oldEffects = new EffectSetEntity
        {
            Id = Guid.NewGuid(), Key = "law.sablier.old-effects", DisplayName = "Ancien Sablier",
            Version = version, Status = "Active", CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        var oldLaw = new PalaceLawDefinitionEntity
        {
            Id = Guid.NewGuid(), Key = "law.sablier", Name = "Sablier", DisplayName = "Sablier",
            Version = version, Status = "Active", Visibility = "Visible", ImpactDomainsJson = """["Combat"]""",
            EffectSet = oldEffects, CreatedAtUtc = now, UpdatedAtUtc = now,
        };
        await using (seedContext)
        {
            seedContext.PalaceLawDefinitions.Add(oldLaw);
            await seedContext.SaveChangesAsync();
        }

        await using (var upgrade = fixture.CreateContext(connectionString))
            await CatalogCampaignLawsBootstrap.ApplyAsync(upgrade);

        await using var verify = fixture.CreateContext(connectionString);
        var law = await verify.PalaceLawDefinitions.AsNoTracking().Include(law => law.EffectSet)
            .ThenInclude(set => set!.Effects).SingleAsync(law => law.Key == oldLaw.Key);
        law.Id.Should().Be(oldLaw.Id);
        law.Version.Should().Be("campaign-laws-3");
        law.EffectSetId.Should().NotBe(oldEffects.Id);
        law.EffectSet!.Effects.Should().ContainSingle(effect =>
            effect.EffectType == "EnableTurnOrderReverse" && effect.Duration == "UntilRoomEnds");
        (await verify.EffectSets.AnyAsync(set => set.Id == oldEffects.Id)).Should().BeTrue();
        (await verify.PalaceLawDefinitions.CountAsync()).Should().Be(27);

        await CatalogCampaignLawsBootstrap.ApplyAsync(verify);
        (await verify.EffectSets.CountAsync(set => set.Key == "law.sablier.campaign-laws-3")).Should().Be(1);
    }
}
