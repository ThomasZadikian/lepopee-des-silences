using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.HallRest;

public sealed record UseHallExitRestCommand(Guid RunId, Guid RoomId, Guid PlayerId) : IRequest<RunDto>;

public sealed class UseHallExitRestCommandHandler(IRunRepository runs) : IRequestHandler<UseHallExitRestCommand, RunDto>
{
    public async Task<RunDto> Handle(UseHallExitRestCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        if (run.CurrentRoomId.Value != request.RoomId || !run.CanUseHallExitRest)
            throw new ConflictException("Le feu de sortie est accessible une seule fois, quand la porte du Hall est ouverte.");

        run.UseHallExitRest();
        await runs.UpdateAsync(run, cancellationToken);
        return RunDto.FromDomain(run);
    }
}
