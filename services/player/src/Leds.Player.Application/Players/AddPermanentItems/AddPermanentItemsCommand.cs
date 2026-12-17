using MediatR;
using Leds.Player.Domain.Players;

namespace Leds.Player.Application.Players.AddPermanentItems;

public sealed record AddPermanentItemsCommand(
    Guid PlayerId,
    Guid CharacterId,
    IReadOnlyCollection<string> ItemDefinitionKeys,
    Guid? SourceRunId,
    PlayerItemOrigin? Origin = null) : IRequest<PlayerProfileDto>;
