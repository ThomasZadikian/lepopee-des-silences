using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Leds.GameEngine.Infrastructure.Persistence;

public sealed class GameEngineDbContextFactory : IDesignTimeDbContextFactory<GameEngineDbContext>
{
    public GameEngineDbContext CreateDbContext(string[] args)
    {
        var configured = Environment.GetEnvironmentVariable("GAME_ENGINE_DB_CONNECTION_STRING");
        var connectionString = string.IsNullOrWhiteSpace(configured)
            ? "Host=localhost;Port=5432;Database=leds_game_engine;Username=postgres"
            : configured;
        var optionsBuilder = new DbContextOptionsBuilder<GameEngineDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new GameEngineDbContext(optionsBuilder.Options);
    }
}
