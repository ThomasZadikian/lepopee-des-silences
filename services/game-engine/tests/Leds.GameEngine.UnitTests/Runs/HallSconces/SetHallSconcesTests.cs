using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.HallSconces;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Xunit;

namespace Leds.GameEngine.UnitTests.Runs.HallSconces;

public sealed class SetHallSconcesTests
{
    [Fact]
    public async Task PersistsOnlyTheRoomLightingChangeAndCanRelightIt()
    {
        var (run, handler) = await SetUpAsync();
        var request = new SetHallSconcesCommand(run.Id.Value, run.CurrentRoom.Id.Value, run.PlayerId, true);
        var receipt = await handler.Handle(request, CancellationToken.None);
        Assert.True(receipt.HallSconcesExtinguished);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run.CurrentRoom, run.Id.Value));
        Assert.True(RoomDto.FromDomain(reloaded).HallSconcesExtinguished);
        Assert.Equal(run.CurrentRoom.AvailableNodes.Count, reloaded.AvailableNodes.Count);
        await handler.Handle(request with { Extinguished = false }, CancellationToken.None);
        Assert.False(run.CurrentRoom.HallSconcesExtinguished);
    }

    [Fact]
    public async Task RejectsAnotherOwnersRunAndAnOutdatedRoom()
    {
        var (run, handler) = await SetUpAsync();
        var request = new SetHallSconcesCommand(run.Id.Value, run.CurrentRoom.Id.Value, run.PlayerId, true);
        await Assert.ThrowsAsync<NotFoundException>(() =>
            handler.Handle(request with { PlayerId = Guid.NewGuid() }, CancellationToken.None));
        await Assert.ThrowsAsync<ConflictException>(() =>
            handler.Handle(request with { RoomId = Guid.NewGuid() }, CancellationToken.None));
        Assert.False(run.CurrentRoom.HallSconcesExtinguished);
    }

    private static async Task<(Domain.Runs.Run, SetHallSconcesCommandHandler)> SetUpAsync()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.CurrentRoom.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null,
            null, null, null, null, false));
        var runs = new StubRunRepository();
        await runs.AddAsync(run, CancellationToken.None);
        return (run, new SetHallSconcesCommandHandler(runs));
    }
}
