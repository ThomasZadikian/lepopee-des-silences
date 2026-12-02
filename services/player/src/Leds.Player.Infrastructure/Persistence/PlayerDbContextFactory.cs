using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leds.Player.Infrastructure.Persistence;

public sealed class PlayerDbContextFactory : IDesignTimeDbContextFactory<PlayerDbContext>
{
    public PlayerDbContext CreateDbContext(string[] args)
    {
        var configured = Environment.GetEnvironmentVariable("PLAYER_DB_CONNECTION_STRING");
        var connectionString = string.IsNullOrWhiteSpace(configured)
            ? "Host=localhost;Port=5433;Database=leds_player;Username=postgres"
            : configured;
        var optionsBuilder = new DbContextOptionsBuilder<PlayerDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new PlayerDbContext(optionsBuilder.Options);
    }
}
