using MediatR;

namespace Leds.GameEngine.Application.Runs.SelectNode;

public sealed record SelectNodeCommand(Guid RunId, Guid NodeId)
    : IRequest<SelectNodeResponse>;
