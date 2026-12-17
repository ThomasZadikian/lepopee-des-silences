using FluentAssertions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class RunForcedWeatherTests
{
    [Fact]
    public void ForceWeather_ShouldReplaceCurrentWeatherAndKeepRemainingRoomPlan()
    {
        var run = CreateRun();

        run.ForceWeather(6, 3, "item.flacon-orage");

        run.GetActiveModifiers(RunModifierType.RoomClimate)
            .Single().Value.Should().Be(6);
        run.GetActiveModifiers(RunModifierType.ForcedWeatherPlan)
            .Single().Value.Should().Be(602);
    }

    [Fact]
    public void RerollCurrentWeather_ShouldCycleCanonicalWeather()
    {
        var run = CreateRun();
        run.ForceWeather(5, 1, "test");

        run.RerollCurrentWeather("item.girouette-os");

        run.GetActiveModifiers(RunModifierType.RoomClimate)
            .Single().Value.Should().Be(6);
    }

    [Fact]
    public void NormalRoomDrawRemainsStableWhileResumingAndEndsAtTheDoor()
    {
        var run = CreateRun();
        run.AssignAmbientWeatherForCurrentRoom();
        run.CaptureRoomEntryState();
        var roomId = run.CurrentRoom.Id.Value;
        var originalClimate = RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate;
        originalClimate.Should().NotBeNull();
        run.AssignAmbientWeatherForCurrentRoom();
        run.RunModifiers.Should().ContainSingle(modifier => modifier.Type == RunModifierType.RoomClimate);

        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        run.ExitMidRoom(DateTimeOffset.UtcNow);
        run.Resume();
        RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate.Should().Be(originalClimate);

        TestGameEngineFactory.ConfirmExitToNextRoom(run);
        run.AssignAmbientWeatherForCurrentRoom();

        run.GetActiveModifiers(RunModifierType.RoomClimate)
            .Should().ContainSingle(modifier => modifier.ExpiresAtRoomId != roomId);
    }

    [Theory]
    [InlineData(RunMode.DeveloperSandbox)]
    [InlineData(RunMode.DeveloperCombatTraining)]
    public void DeveloperRunsDoNotAutomaticallyRollWeather(RunMode mode)
    {
        var run = TestGameEngineFactory.CreateRun(mode: mode);
        run.AssignAmbientWeatherForCurrentRoom();

        RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate.Should().BeNull();
    }

    [Fact]
    public void ItemWeatherTakesPrecedenceOverALawRegardlessOfInsertionOrder()
    {
        var run = CreateRun();
        run.AssignAmbientWeatherForCurrentRoom();
        run.ForceWeather(6, 2, "item.flacon-orage");
        run.PromulgateLaw(PalaceLaw.Create("law.voile", "Loi du Voile", "1",
            [PalaceLawDomain.Combat],
            [PalaceLawEffect.Create(RunModifierType.RoomClimate, 5, RunModifierDuration.UntilRoomEnds)]));

        RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate.Should().Be("Orage");

        TestGameEngineFactory.ConfirmExitToNextRoom(run);
        RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate.Should().Be("Orage");

        TestGameEngineFactory.ConfirmExitToNextRoom(run);
        RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers).ActiveClimate.Should().BeNull();
    }

    [Fact]
    public void DevToolsCanSuppressWeatherInTheCurrentRoomWithoutLosingAnItemPlan()
    {
        var run = CreateRun();
        run.AssignAmbientWeatherForCurrentRoom();
        run.ForceWeather((int)RoomClimate.Orage, 2, "item.flacon-orage");
        run.DebugSetCurrentRoomWeather(RoomClimate.PluieDeCendres);
        run.DebugSetCurrentRoomWeather(null);
        var dto = RunDto.FromDomain(run);
        dto.CurrentRoom.ActiveClimate.Should().BeNull();
        dto.ActiveModifiers.Should().NotBeNull().And.NotContain(modifier => modifier.Type == "RoomClimate");

        TestGameEngineFactory.ConfirmExitToNextRoom(run);
        run.AssignAmbientWeatherForCurrentRoom();
        dto = RunDto.FromDomain(run);
        dto.CurrentRoom.ActiveClimate.Should().Be("Orage");
        dto.ActiveModifiers.Should().ContainSingle(modifier => modifier.Type == "RoomClimate");
    }

    [Fact]
    public void RewindingAnItemWeatherChangeRestoresTheWeatherAtEntry()
    {
        var run = CreateRun();
        run.ForceWeather((int)RoomClimate.Orage, 1, "item.flacon-orage");
        run.CaptureRoomEntryState();
        run.RerollCurrentWeather("item.girouette-os");
        RoomWeather.Resolve(run.CurrentRoomId.Value, run.RunModifiers).Should().Be(RoomClimate.PluieDeCendres);

        run = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        run.ExitMidRoom(DateTimeOffset.UtcNow);
        run.Resume();

        RoomWeather.Resolve(run.CurrentRoomId.Value, run.RunModifiers).Should().Be(RoomClimate.Orage);
    }

    [Fact]
    public void TheCampaignPoolCanReachAllNineClimates()
    {
        var runId = Guid.Parse("5644df7a-1b4a-4f97-af28-573cd776cec0");
        var roomIds = Enumerable.Range(1, 200).Select(index => new Guid(index, 0, 0, new byte[8])).ToArray();
        var draws = roomIds.Select(roomId => RoomWeather.Draw("weather-test", runId, roomId)).ToArray();
        draws.Distinct().Should().BeEquivalentTo(Enum.GetValues<RoomClimate>());
        draws.Should().Equal(roomIds.Select(roomId => RoomWeather.Draw("weather-test", runId, roomId)));
    }

    private static Run CreateRun() => Run.StartNew(
        Guid.NewGuid(),
        "weather-seed",
        "test",
        "test",
        TestGameEngineFactory.CreateThresholdRoom(),
        DateTimeOffset.UtcNow,
            emotionalAffinityMatrix: Leds.GameEngine.UnitTests.Common.TestEmotionalAffinityMatrix.Create());
}
