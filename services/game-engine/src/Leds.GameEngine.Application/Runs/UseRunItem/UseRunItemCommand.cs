using MediatR;

namespace Leds.GameEngine.Application.Runs.UseRunItem;

public sealed record UseRunItemCommand(Guid RunId, Guid ItemId, Guid? TargetCharacterId = null, Guid? PlayerId = null)
    : IRequest<UseRunItemResponse>;