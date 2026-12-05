using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

public sealed record UseTacticalItemCommand(
    Guid RunId,
    Guid ItemId,
    Guid? TargetCombatantId = null,
    Guid? ActorId = null)
    : IRequest<TacticalCombatResponse>;
