using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.UseThresholdLantern;

public sealed record UseThresholdLanternCommand(Guid RunId, Guid NodeId, Guid PlayerId)
    : IRequest<UseThresholdLanternResponse>;

public sealed record UseThresholdLanternResponse(RunDto Run);

public sealed class UseThresholdLanternCommandHandler(IRunRepository repository, IClock clock)
    : IRequestHandler<UseThresholdLanternCommand, UseThresholdLanternResponse>
{
    public async Task<UseThresholdLanternResponse> Handle(UseThresholdLanternCommand request, CancellationToken ct)
    {
        var run = await repository.GetByIdAsync(new RunId(request.RunId), ct);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        if (!run.ThresholdLanternEligibleBranches().Contains(request.NodeId))
            throw new ConflictException("La Lanterne ne peut éclairer qu’un embranchement accessible, hors combat.");

        run.UseThresholdLantern(request.NodeId, clock.UtcNow);
        await repository.UpdateAsync(run, ct);

        return new UseThresholdLanternResponse(RunDto.FromDomain(run));
    }
}
