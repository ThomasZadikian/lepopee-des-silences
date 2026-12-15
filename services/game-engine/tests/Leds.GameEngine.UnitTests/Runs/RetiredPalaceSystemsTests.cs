using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RetiredPalaceSystemsTests
{
    [Fact]
    public void OldRunWithAdaptiveRoomAndMemoryRestoresWithoutEitherEffect()
    {
        var original = TestGameEngineFactory.CreateRun();
        original.DebugSetCurrentRoomWeather(RoomClimate.Heatwave);
        original.AddRunModifier(RunModifier.Create(RunModifierType.StartingGuardBonus, 2,
            RunModifierDuration.UntilRunEnds, "fixture", "legacy"));
        var saved = RunPersistenceMapper.ToEntity(original);
        saved.Rooms.Single().PalaceState = "Painful";
        saved.RunModifiers.Single(modifier => modifier.SourceKey == "legacy").Type = "PalaceCombatMemory";

        var restored = RunPersistenceMapper.ToDomain(saved);
        var dto = RunDto.FromDomain(restored);

        dto.CurrentRoom.ActiveClimate.Should().Be("Heatwave");
        dto.ActiveModifiers.Should().NotBeNull().And.ContainSingle();
        restored.GetActiveModifiers(RunModifierType.StartingGuardBonus).Should().BeEmpty();
        RunPersistenceMapper.ToEntity(restored).Rooms.Single().PalaceState.Should().Be("Neutral");
    }
}
