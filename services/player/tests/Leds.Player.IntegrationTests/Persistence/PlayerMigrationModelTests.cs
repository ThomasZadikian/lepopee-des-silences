using FluentAssertions;
using Leds.Player.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leds.Player.IntegrationTests.Persistence;

public sealed class PlayerMigrationModelTests
{
    [Fact]
    public void Current_model_should_match_the_latest_migration_snapshot()
    {
        var options = new DbContextOptionsBuilder<PlayerDbContext>()
            .UseNpgsql("Host=localhost;Database=model_check;Username=model_check;Password=model_check")
            .Options;

        using var context = new PlayerDbContext(options);

        context.Database.HasPendingModelChanges().Should().BeFalse();
    }
}
