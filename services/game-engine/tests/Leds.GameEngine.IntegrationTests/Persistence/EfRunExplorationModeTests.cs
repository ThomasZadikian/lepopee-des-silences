using FluentAssertions;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Leds.GameEngine.IntegrationTests.Persistence;

[Collection("GameEnginePostgres")]
public sealed class EfRunExplorationModeTests(GameEnginePostgresFixture fixture)
{
    [Fact]
    public async Task Rows_from_before_the_column_are_rehydrated_as_legacy()
    {
        var (database, connectionString) = fixture.CreateContext();
        using var setup = database;
        setup.Database.HasPendingModelChanges().Should().BeFalse();
        var run = StartRun();
        await new EfRunRepository(setup).AddAsync(run, CancellationToken.None);

        // Roll a disposable database down to the actual preceding schema, leaving the row in
        // place, then apply the additive migration just as an installed copy would.
        await setup.GetService<IMigrator>().MigrateAsync("20261219180000_PersistSpatialHallPreviewSessions");
        await setup.Database.MigrateAsync();

        using var verify = fixture.CreateContext(connectionString);
        var row = await verify.Runs.AsNoTracking().SingleAsync();
        row.Id.Should().Be(run.Id.Value);
        row.Seed.Should().Be(run.Seed);
        row.ExplorationMode.Should().Be(0);
        var loaded = await new EfRunRepository(verify).GetByIdAsync(run.Id, CancellationToken.None);
        loaded!.ExplorationMode.Should().Be(ExplorationMode.LegacyNode);
        loaded.Mode.Should().Be(RunMode.Normal);
    }

    [Fact]
    public async Task A_new_spatial_run_keeps_its_mode_after_a_normal_optimistic_update()
    {
        var (database, connectionString) = fixture.CreateContext();
        using var first = database;
        var legacy = StartRun();
        var spatial = StartRun(ExplorationMode.Spatial);
        var repository = new EfRunRepository(first);
        await repository.AddAsync(legacy, CancellationToken.None);
        await repository.AddAsync(spatial, CancellationToken.None);

        using var second = fixture.CreateContext(connectionString);
        var writer = new EfRunRepository(second);
        var loaded = (await writer.GetByIdAsync(spatial.Id, CancellationToken.None))!;
        loaded.ExplorationMode.Should().Be(ExplorationMode.Spatial);
        loaded.Mode.Should().Be(RunMode.Normal);
        loaded.AddMemoryFragment("exploration-mode-test");
        await writer.UpdateAsync(loaded, CancellationToken.None);

        using var third = fixture.CreateContext(connectionString);
        var reader = new EfRunRepository(third);
        var updated = (await reader.GetByIdAsync(spatial.Id, CancellationToken.None))!;
        updated.ExplorationMode.Should().Be(ExplorationMode.Spatial);
        updated.Revision.Should().Be(1);
        updated.MemoryFragments.Should().Contain("exploration-mode-test");
        (await reader.GetByIdAsync(legacy.Id, CancellationToken.None))!
            .ExplorationMode.Should().Be(ExplorationMode.LegacyNode);
    }

    private static Run StartRun(ExplorationMode mode = ExplorationMode.LegacyNode) =>
        Run.StartNew(Guid.NewGuid(), "persistence", Room.InfiniteWayLayout, "v1",
            Room.Create(0, RoomType.Memory, "test", null, [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]),
            DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Common.TestEmotionalAffinityMatrix.Create(),
            explorationMode: mode);
}
