using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Runs;
using MediatR;

namespace Leds.GameEngine.Application.Runs.EntranceMerchant;

public sealed record OpenEntranceMerchantCommand(Guid RunId, Guid RoomId, Guid PlayerId)
    : IRequest<OpenEntranceMerchantResponse>;

public sealed record OpenEntranceMerchantResponse(RunDto Run, RewardOfferDto RewardOffer);

public sealed class OpenEntranceMerchantCommandHandler(IRunRepository runs, RewardOfferFactory factory)
    : IRequestHandler<OpenEntranceMerchantCommand, OpenEntranceMerchantResponse>
{
    public async Task<OpenEntranceMerchantResponse> Handle(OpenEntranceMerchantCommand request, CancellationToken cancellationToken)
    {
        var run = await runs.GetByIdAsync(new RunId(request.RunId), cancellationToken);
        if (run is null || run.PlayerId != request.PlayerId)
            throw new NotFoundException("Run", request.RunId);

        var room = run.CurrentRoom;
        if (room.Id.Value != request.RoomId || !run.CanOpenEntranceMerchant)
            throw new ConflictException("Le Comptoir n’est accessible qu’à l’entrée de la pièce.");

        var offer = await factory.CreateMerchantRewardOfferAsync(run.Seed, run.Id.Value, room.Id.Value,
            cancellationToken, saleItems: run.RunItems, isHall: room.IsEntranceHall, atEntrance: true);
        run.OpenEntranceMerchant(offer.Id);
        await runs.UpdateWithRewardAsync(run, offer, cancellationToken);
        return new OpenEntranceMerchantResponse(RunDto.FromDomain(run), RewardOfferDto.FromDomain(offer));
    }
}
