using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class RunExplorationModeTests
{
    [Fact]
    public void Existing_callers_start_in_legacy_without_changing_gameplay_mode()
    {
        var run = Run.StartNew(Guid.NewGuid(), "legacy", Room.InfiniteWayLayout, "v1", InitialRoom(),
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(),
            mode: RunMode.DeveloperSandbox);

        run.ExplorationMode.Should().Be(ExplorationMode.LegacyNode);
        run.Mode.Should().Be(RunMode.DeveloperSandbox);
    }

    [Theory]
    [InlineData(ExplorationMode.LegacyNode, 0, "legacyNode")]
    [InlineData(ExplorationMode.Spatial, 1, "spatial")]
    public void Entity_and_run_dto_roundtrip_the_explicit_mode(
        ExplorationMode mode, int expectedStorage, string expectedWire)
    {
        var run = Run.StartNew(Guid.NewGuid(), "explicit", Room.InfiniteWayLayout, "v1", InitialRoom(),
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(),
            explorationMode: mode);
        var entity = RunPersistenceMapper.ToEntity(run);
        entity.ExplorationMode.Should().Be(expectedStorage);
        var restored = RunPersistenceMapper.ToDomain(entity);
        restored.ExplorationMode.Should().Be(mode);
        restored.Mode.Should().Be(RunMode.Normal);

        var dto = RunDto.FromDomain(restored);
        dto.ExplorationMode.Should().Be(expectedWire);
        using var wire = JsonDocument.Parse(JsonSerializer.Serialize(dto, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        wire.RootElement.GetProperty("explorationMode").GetString().Should().Be(expectedWire);
        wire.RootElement.GetProperty("mode").GetString().Should().Be("Normal");
    }

    [Fact]
    public void An_unknown_mode_never_silently_switches_a_run_to_legacy()
    {
        var throwing = () => Run.StartNew(Guid.NewGuid(), "explicit", Room.InfiniteWayLayout, "v1", InitialRoom(),
            DateTimeOffset.UtcNow, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create(),
            explorationMode: (ExplorationMode)72);
        throwing.Should().Throw<DomainException>();
    }

    private static Room InitialRoom() => Room.Create(0, RoomType.Memory, "test", null,
        [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
}
