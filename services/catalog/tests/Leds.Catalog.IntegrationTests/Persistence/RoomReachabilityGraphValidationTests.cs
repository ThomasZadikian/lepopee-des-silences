using FluentAssertions;
using Leds.Catalog.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leds.Catalog.IntegrationTests.Persistence;

/// <summary>Checks persisted room and world relationships on a synthetic graph.</summary>
[Collection("CatalogPostgres")]
public sealed class RoomReachabilityGraphValidationTests
{
    private readonly CatalogPostgresFixture _fixture;

    public RoomReachabilityGraphValidationTests(CatalogPostgresFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task ReachabilityEdges_ShouldNeverReferenceAMissingRoom()
    {
        var (context, _) = _fixture.CreateContext();
        await using var _ = context;
        await CatalogContractFixture.SeedAsync(context);

        var roomIds = await context.RoomDefinitions.Select(r => r.Id).ToListAsync();
        var edges = await context.RoomReachability.ToListAsync();

        edges.Should().OnlyContain(edge => roomIds.Contains(edge.FromRoomDefinitionId) && roomIds.Contains(edge.ToRoomDefinitionId));
    }

    [Fact]
    public async Task EachWorld_ShouldHaveExactlyOneEntryRoom()
    {
        var (context, _) = _fixture.CreateContext();
        await using var _ = context;
        await CatalogContractFixture.SeedAsync(context);

        var worlds = await context.WorldDefinitions.ToListAsync();
        worlds.Should().NotBeEmpty();

        foreach (var world in worlds)
        {
            var entryRoomExists = await context.RoomDefinitions.AnyAsync(r => r.Id == world.EntryRoomDefinitionId);
            entryRoomExists.Should().BeTrue(because: $"the World '{world.Key}' must have a resolvable entry room");
        }
    }

    [Fact]
    public async Task MainWorldRooms_ShouldAllBeAssignedToTheWorld()
    {
        var (context, _) = _fixture.CreateContext();
        await using var _ = context;
        await CatalogContractFixture.SeedAsync(context);

        var palais = await context.WorldDefinitions.SingleAsync(w => w.Key == "fixture-world");
        var hallDentree = await context.RoomDefinitions.SingleAsync(r => r.Key == "fixture.room.main-entry");

        hallDentree.WorldDefinitionId.Should().Be(palais.Id);

        var palaisRoomCount = await context.RoomDefinitions.CountAsync(r => r.WorldDefinitionId == palais.Id);
        palaisRoomCount.Should().Be(4);
    }

    [Theory]
    [InlineData("fixture.room.chain-head", "fixture.room.chain-middle", "fixture.room.chain-end")]
    public async Task StrictChain_ShouldBeLinearAndConvergeToAnEmptyChildList(params string[] chainKeysInOrder)
    {
        var (context, _) = _fixture.CreateContext();
        await using var _ = context;
        await CatalogContractFixture.SeedAsync(context);

        for (var i = 0; i < chainKeysInOrder.Length; i++)
        {
            var room = await context.RoomDefinitions
                .Include(r => r.ReachableTo).ThenInclude(edge => edge.ToRoomDefinition)
                .SingleAsync(r => r.Key == chainKeysInOrder[i]);

            if (i == chainKeysInOrder.Length - 1)
            {
                room.ReachableTo.Should().BeEmpty(because: $"'{room.Key}' ends the chain and must fall back to the World entry room");
            }
            else
            {
                room.ReachableTo.Should().ContainSingle(because: $"'{room.Key}' must have exactly one strict-chain child");
                room.ReachableTo.Single().ToRoomDefinition.Key.Should().Be(chainKeysInOrder[i + 1]);
            }
        }
    }
}
