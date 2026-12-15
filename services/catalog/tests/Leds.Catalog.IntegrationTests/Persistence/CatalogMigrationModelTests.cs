using FluentAssertions;
using Leds.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.IntegrationTests.Persistence;

public sealed class CatalogMigrationModelTests
{
    [Fact]
    public void Current_model_should_match_the_latest_migration_snapshot()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseNpgsql("Host=localhost;Database=model_check;Username=model_check;Password=model_check")
            .Options;

        using var context = new CatalogDbContext(options);

        context.Database.HasPendingModelChanges().Should().BeFalse();
    }
}
