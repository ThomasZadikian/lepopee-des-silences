using System.Text.Json;
using FluentAssertions;
using Leds.Player.Application.Internal.ConsumeRunOutcome;
using Leds.Player.Domain.Players;
using Leds.Player.Infrastructure.Persistence;
using Leds.Player.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Leds.Player.IntegrationTests.Persistence;

[Collection("PlayerPostgres")]
public sealed class RunOutcomeProjectionTests(PlayerPostgresFixture fixture)
{
    [Fact]
    public async Task Handle_ShouldApplyConcurrentDeliveriesOfSameEventOnlyOnce()
    {
        var (context, connectionString) = fixture.CreateContext();
        await using var database = context;
        var profile = await CreatePlayerAsync(database);
        var command = CreateCommand(profile.Id);

        await using var first = fixture.CreateContext(connectionString);
        await using var second = fixture.CreateContext(connectionString);
        var results = await Task.WhenAll(
            CreateHandler(first).Handle(command, CancellationToken.None),
            CreateHandler(second).Handle(command, CancellationToken.None));

        results.Should().OnlyContain(result => result.Processed);
        results.Count(result => result.Reason is null).Should().Be(1);
        results.Count(result => result.Reason == "Event already processed (idempotent).").Should().Be(1);

        await using var verification = fixture.CreateContext(connectionString);
        var reloaded = await new EfPlayerProfileRepository(verification).GetByIdAsync(profile.Id, CancellationToken.None);
        reloaded!.Progression.TotalRunsCompleted.Should().Be(1);
        (await verification.ProcessedIntegrationEvents.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Handle_ShouldKeepBothIncrements_WhenDifferentEventsForOnePlayerOverlap()
    {
        var (context, connectionString) = fixture.CreateContext();
        await using var database = context;
        var profile = await CreatePlayerAsync(database);

        await using var first = fixture.CreateContext(connectionString);
        await using var second = fixture.CreateContext(connectionString);
        var results = await Task.WhenAll(
            CreateHandler(first).Handle(CreateCommand(profile.Id), CancellationToken.None),
            CreateHandler(second).Handle(CreateCommand(profile.Id), CancellationToken.None));

        results.Should().OnlyContain(result => result.Processed && result.Reason == null);

        await using var verification = fixture.CreateContext(connectionString);
        var reloaded = await new EfPlayerProfileRepository(verification).GetByIdAsync(profile.Id, CancellationToken.None);
        reloaded!.Progression.TotalRunsCompleted.Should().Be(2);
        (await verification.ProcessedIntegrationEvents.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task Handle_ShouldAllowRetry_WhenProfileDoesNotExistYet()
    {
        var (context, connectionString) = fixture.CreateContext();
        await using var database = context;
        var profile = PlayerProfile.Create("Test player", DateTimeOffset.UtcNow);
        var command = CreateCommand(profile.Id);

        await using (var attempt = fixture.CreateContext(connectionString))
        {
            var result = await CreateHandler(attempt).Handle(command, CancellationToken.None);
            result.Processed.Should().BeFalse();
            result.Reason.Should().Contain("not found");
        }

        (await database.ProcessedIntegrationEvents.CountAsync()).Should().Be(0);
        await new EfPlayerProfileRepository(database).SaveAsync(profile, CancellationToken.None);

        await using var retry = fixture.CreateContext(connectionString);
        (await CreateHandler(retry).Handle(command, CancellationToken.None)).Processed.Should().BeTrue();
        (await retry.ProcessedIntegrationEvents.CountAsync()).Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_ShouldLeaveNeitherWriteCommitted_WhenEitherWriteFails(bool failMarker)
    {
        var (context, connectionString) = fixture.CreateContext();
        await using var database = context;
        var profile = await CreatePlayerAsync(database);
        var command = CreateCommand(profile.Id);

        var constraint = failMarker
            ? "ALTER TABLE player_processed_integration_events ADD CONSTRAINT projection_test_fail CHECK (false)"
            : "ALTER TABLE player_profiles ADD CONSTRAINT projection_test_fail CHECK (total_runs_completed = 0)";
        await database.Database.ExecuteSqlRawAsync(constraint);

        await using (var attempt = fixture.CreateContext(connectionString))
        {
            var handle = () => CreateHandler(attempt).Handle(command, CancellationToken.None);
            if (failMarker)
            {
                var exception = await handle.Should().ThrowAsync<Npgsql.PostgresException>();
                exception.Which.SqlState.Should().Be(Npgsql.PostgresErrorCodes.CheckViolation);
            }
            else
            {
                var exception = await handle.Should().ThrowAsync<DbUpdateException>();
                exception.Which.InnerException.Should().BeOfType<Npgsql.PostgresException>()
                    .Which.SqlState.Should().Be(Npgsql.PostgresErrorCodes.CheckViolation);
            }
        }

        await using (var verification = fixture.CreateContext(connectionString))
        {
            var reloaded = await new EfPlayerProfileRepository(verification).GetByIdAsync(profile.Id, CancellationToken.None);
            reloaded!.Progression.TotalRunsCompleted.Should().Be(0);
            (await verification.ProcessedIntegrationEvents.CountAsync()).Should().Be(0);
        }

        var removeConstraint = failMarker
            ? "ALTER TABLE player_processed_integration_events DROP CONSTRAINT projection_test_fail"
            : "ALTER TABLE player_profiles DROP CONSTRAINT projection_test_fail";
        await database.Database.ExecuteSqlRawAsync(removeConstraint);

        await using var retry = fixture.CreateContext(connectionString);
        (await CreateHandler(retry).Handle(command, CancellationToken.None)).Processed.Should().BeTrue();

        await using var afterRetry = fixture.CreateContext(connectionString);
        var afterRetryProfile = await new EfPlayerProfileRepository(afterRetry).GetByIdAsync(profile.Id, CancellationToken.None);
        afterRetryProfile!.Progression.TotalRunsCompleted.Should().Be(1);
        (await afterRetry.ProcessedIntegrationEvents.CountAsync()).Should().Be(1);
    }

    private static ConsumeRunOutcomeCommandHandler CreateHandler(PlayerDbContext context) => new(
        new EfPlayerProfileRepository(context), new EfProcessedIntegrationEventRepository(context), TimeProvider.System);

    private static async Task<PlayerProfile> CreatePlayerAsync(PlayerDbContext context)
    {
        var profile = PlayerProfile.Create("Test player", DateTimeOffset.UtcNow);
        await new EfPlayerProfileRepository(context).SaveAsync(profile, CancellationToken.None);
        return profile;
    }

    private static ConsumeRunOutcomeCommand CreateCommand(PlayerId playerId)
    {
        var eventId = Guid.NewGuid();
        var occurredAt = DateTime.UtcNow;
        return new ConsumeRunOutcomeCommand(
            eventId,
            "RunCompletedIntegrationEvent",
            "1.0",
            occurredAt,
            JsonSerializer.Serialize(new
            {
                EventId = eventId,
                OccurredAtUtc = occurredAt,
                RunId = Guid.NewGuid(),
                PlayerId = playerId.Value,
                Seed = "test-seed",
                FinalDepth = 1,
                GeneratorVersion = "1.0"
            }));
    }
}
