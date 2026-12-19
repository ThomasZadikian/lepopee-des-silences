using FluentAssertions;
using Leds.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.IntegrationTests.Persistence;

[Collection("CatalogPostgres")]
public sealed class HallButlerBalanceTests(CatalogPostgresFixture fixture)
{
    [Fact]
    public async Task RepublishingTheHallUpgradesFearBowOnceWithoutChangingService()
    {
        const string bow = "skill.hall.butler.bow-fear";
        const string service = "skill.hall.plateau.service";
        var (seed, connection) = fixture.CreateContext();
        Guid id;
        DateTime serviceUpdated;
        await using (seed)
        {
            await CatalogHallCombatLoopBootstrap.ApplyAsync(seed);
            var skill = await seed.SkillDefinitions.SingleAsync(s => s.Key == bow);
            id = skill.Id;
            skill.Version = "hall-campaign-1.0.0";
            skill.Power = skill.BasePower = 16;
            await seed.SaveChangesAsync();
            serviceUpdated = await seed.SkillDefinitions.AsNoTracking().Where(s => s.Key == service)
                .Select(s => s.UpdatedAtUtc).SingleAsync();
        }

        await using var upgrade = fixture.CreateContext(connection);
        await CatalogHallCombatLoopBootstrap.ApplyAsync(upgrade);
        var adjusted = await upgrade.SkillDefinitions.AsNoTracking().SingleAsync(s => s.Key == bow);
        adjusted.Id.Should().Be(id);
        adjusted.Power.Should().Be(8);
        adjusted.BasePower.Should().Be(8);
        adjusted.ManaCost.Should().Be(15);
        adjusted.Cooldown.Should().Be(4);

        await using var replay = fixture.CreateContext(connection);
        await CatalogHallCombatLoopBootstrap.ApplyAsync(replay);
        (await replay.SkillDefinitions.SingleAsync(s => s.Key == bow)).UpdatedAtUtc.Should().Be(adjusted.UpdatedAtUtc);
        (await replay.SkillDefinitions.SingleAsync(s => s.Key == service)).UpdatedAtUtc.Should().Be(serviceUpdated);
    }
}
