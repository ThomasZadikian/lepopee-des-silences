using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Rooms;
using MediatR;

namespace Leds.GameEngine.Application.Runs.HallSconces;

public sealed record SetHallSconcesCommand(Guid RunId, Guid RoomId, Guid PlayerId, bool Extinguished)
    : IRequest<HallSconcesResponse>;

public sealed record HallSconcesResponse(Guid RoomId, bool HallSconcesExtinguished);

public sealed class SetHallSconcesCommandHandler(IRunRepository runs)
    : IRequestHandler<SetHallSconcesCommand, HallSconcesResponse>
{
    public async Task<HallSconcesResponse> Handle(SetHallSconcesCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        var room = run.CurrentRoom;
        if (room.Id.Value != request.RoomId || !room.IsEntranceHall || run.Status != RunStatus.Active
            || (!run.HasActiveCombat && room.State != RoomState.Active))
            throw new ConflictException("Les appliques ne sont pas accessibles à cet instant.");

        if (room.HallSconcesExtinguished != request.Extinguished)
        {
            room.SetHallSconces(request.Extinguished);
            await runs.UpdateAsync(run, cancellationToken);
        }
        return new HallSconcesResponse(room.Id.Value, room.HallSconcesExtinguished);
    }
}
