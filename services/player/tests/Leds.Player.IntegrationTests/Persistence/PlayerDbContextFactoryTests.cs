using Leds.Player.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Leds.Player.IntegrationTests.Persistence;

public sealed class PlayerDbContextFactoryTests
{
    private const string ConnectionVariable = "PLAYER_DB_CONNECTION_STRING";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void UsesLocalMigrationDefaultsWithoutEmbeddingACredential(string? overrideValue)
    {
        var previous = Environment.GetEnvironmentVariable(ConnectionVariable);
        try
        {
            Environment.SetEnvironmentVariable(ConnectionVariable, overrideValue);
            using var context = new PlayerDbContextFactory().CreateDbContext([]);
            var connection = new NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());

            Assert.Equal("localhost", connection.Host);
            Assert.Equal(5433, connection.Port);
            Assert.Equal("leds_player", connection.Database);
            Assert.Equal("postgres", connection.Username);
            Assert.True(string.IsNullOrEmpty(connection.Password));
        }
        finally
        {
            Environment.SetEnvironmentVariable(ConnectionVariable, previous);
        }
    }

    [Fact]
    public void UsesTheServiceSpecificOverride()
    {
        const string configured = "Host=migrations.example;Port=6543;Database=upgrade;Username=migrator";
        var previous = Environment.GetEnvironmentVariable(ConnectionVariable);
        try
        {
            Environment.SetEnvironmentVariable(ConnectionVariable, configured);
            using var context = new PlayerDbContextFactory().CreateDbContext([]);

            Assert.Equal(configured, context.Database.GetConnectionString());
        }
        finally
        {
            Environment.SetEnvironmentVariable(ConnectionVariable, previous);
        }
    }
}
