using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.HallTreasure;

public sealed record ClaimHallTreasureCommand(Guid RunId, Guid RoomId, Guid NodeId, Guid PlayerId)
    : IRequest<ClaimHallTreasureResponse>;

public sealed record ClaimHallTreasureResponse(RunDto Run, int PalaceShardsAwarded);

public sealed class ClaimHallTreasureCommandHandler(IRunRepository runs, IOutboxWriter outbox)
    : IRequestHandler<ClaimHallTreasureCommand, ClaimHallTreasureResponse>
{
    public async Task<ClaimHallTreasureResponse> Handle(ClaimHallTreasureCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        var nodeId = new NodeId(request.NodeId);
        if (run.CurrentRoomId.Value != request.RoomId || !run.CanClaimHallTreasure(nodeId))
            throw new ConflictException("Le trésor est accessible une seule fois après la résolution de l’étape, sur ce nœud.");

        run.ClaimHallTreasure(nodeId);
        const int shards = Run.HallTreasurePalaceShards;
        // Like merchant sales, stage Player's credit before the Run revision save, which
        // commits claim and outbox together. Node IDs are unique across room instances.
        await outbox.WriteAsync(new HallTreasurePalaceShardsIntegrationEvent(
            nodeId.Value, run.Id.Value, run.PlayerId, shards), cancellationToken);
        await runs.UpdateAsync(run, cancellationToken);
        return new ClaimHallTreasureResponse(RunDto.FromDomain(run), shards);
    }
}
