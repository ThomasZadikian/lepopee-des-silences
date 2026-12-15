using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.HallTreasure;

public sealed record ClaimHallTreasureCommand(Guid RunId, Guid RoomId, Guid NodeId, Guid PlayerId) : IRequest<RunDto>;

public sealed class ClaimHallTreasureCommandHandler(IRunRepository runs) : IRequestHandler<ClaimHallTreasureCommand, RunDto>
{
    public async Task<RunDto> Handle(ClaimHallTreasureCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        if (run.CurrentRoomId.Value != request.RoomId || run.CurrentRoom.CurrentNodeId?.Value != request.NodeId
            || !run.CanClaimHallTreasure)
            throw new ConflictException("Le trésor est accessible une seule fois après la victoire, sur ce nœud.");

        run.ClaimHallTreasure(new NodeId(request.NodeId));
        await runs.UpdateAsync(run, cancellationToken);
        return RunDto.FromDomain(run);
    }
}
