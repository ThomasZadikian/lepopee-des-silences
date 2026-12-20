using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Common.Exceptions;
using Leds.Player.Domain.Players;
using MediatR;

namespace Leds.Player.Application.Players.AwardCurrency;

public sealed class AwardCurrencyCommandHandler : IRequestHandler<AwardCurrencyCommand, PlayerProfileDto>
{
    private readonly IPlayerProfileRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly IPlayerWalletTransaction _walletTransaction;

    public AwardCurrencyCommandHandler(
        IPlayerProfileRepository repository, TimeProvider timeProvider, IPlayerWalletTransaction walletTransaction)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _walletTransaction = walletTransaction;
    }

    public Task<PlayerProfileDto> Handle(AwardCurrencyCommand request, CancellationToken cancellationToken)
    {
        var playerId = new PlayerId(request.PlayerId);
        return _walletTransaction.RunAsync(playerId, async token =>
        {
            var profile = await _repository.GetByIdAsync(playerId, token)
                ?? throw new NotFoundException("Player", request.PlayerId);

            profile.AwardCurrency(_timeProvider.GetUtcNow(), request.Amount);
            await _repository.SaveAsync(profile, token);
            return PlayerProfileDto.FromDomain(profile);
        }, cancellationToken);
    }
}
