using Leds.Player.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Leds.Player.IntegrationTests;

public sealed class PlayerPostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string? _connectionString;

    public async Task InitializeAsync()
    {
        // Opt in only with a disposable PostgreSQL instance; each test creates a fresh database.
        _connectionString = Environment.GetEnvironmentVariable("LEDS_TEST_POSTGRES_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(_connectionString))
        {
            return;
        }

        _container = new PostgreSqlBuilder("postgres:16")
            .Build();
        await _container.StartAsync();
        _connectionString = _container.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    public (PlayerDbContext Context, string ConnectionString) CreateContext()
    {
        var dbName = $"test_{Guid.NewGuid():N}";
        var connStr = CreateDatabase(
            _connectionString ?? throw new InvalidOperationException("The PostgreSQL fixture is not initialized."),
            dbName);
        var options = new DbContextOptionsBuilder<PlayerDbContext>()
            .UseNpgsql(connStr)
            .Options;
        var context = new PlayerDbContext(options);
        context.Database.Migrate();
        return (context, connStr);
    }

    public PlayerDbContext CreateContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<PlayerDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        return new PlayerDbContext(options);
    }

    private static string CreateDatabase(string baseConnStr, string dbName)
    {
        using var conn = new NpgsqlConnection(baseConnStr);
        conn.Open();
        using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{dbName}\"", conn);
        cmd.ExecuteNonQuery();
        var builder = new NpgsqlConnectionStringBuilder(baseConnStr) { Database = dbName };
        return builder.ConnectionString;
    }
}

[CollectionDefinition("PlayerPostgres")]
public class PlayerPostgresCollection : ICollectionFixture<PlayerPostgresFixture>;
