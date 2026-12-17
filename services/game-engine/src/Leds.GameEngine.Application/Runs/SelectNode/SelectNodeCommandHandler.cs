using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.SelectNode;

public sealed class SelectNodeCommandHandler : IRequestHandler<SelectNodeCommand, SelectNodeResponse>
{
    private readonly IRunRepository _runRepository;

    public SelectNodeCommandHandler(IRunRepository runRepository)
    {
        _runRepository = runRepository;
    }

    public async Task<SelectNodeResponse> Handle(
        SelectNodeCommand request,
        CancellationToken cancellationToken)
    {
        var runId = new RunId(request.RunId);

        var run = await _runRepository.GetByIdAsync(runId, cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);

        run.SelectNode(request.NodeId);

        await _runRepository.UpdateAsync(run, cancellationToken);

        return new SelectNodeResponse(RunDto.FromDomain(run));
    }
}
