using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leds.Catalog.Infrastructure.Persistence;

public sealed class CatalogDbContextFactory : IDesignTimeDbContextFactory<CatalogDbContext>
{
    public CatalogDbContext CreateDbContext(string[] args)
    {
        var configured = Environment.GetEnvironmentVariable("CATALOG_DB_CONNECTION_STRING");
        var connectionString = string.IsNullOrWhiteSpace(configured)
            ? "Host=localhost;Port=5434;Database=leds_catalog;Username=postgres"
            : configured;
        var optionsBuilder = new DbContextOptionsBuilder<CatalogDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new CatalogDbContext(optionsBuilder.Options);
    }
}
