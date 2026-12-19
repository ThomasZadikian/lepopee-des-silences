using Leds.Player.Application.Abstractions;
using Leds.Player.Application.Common.Exceptions;
using Leds.Player.Domain.Players;
using MediatR;

namespace Leds.Player.Application.Players.SpendCurrency;

public sealed class SpendCurrencyCommandHandler : IRequestHandler<SpendCurrencyCommand, SpendCurrencyResult>
{
    private readonly IPlayerProfileRepository _repository;
    private readonly TimeProvider _timeProvider;
    private readonly IPlayerWalletTransaction _walletTransaction;

    public SpendCurrencyCommandHandler(
        IPlayerProfileRepository repository, TimeProvider timeProvider, IPlayerWalletTransaction walletTransaction)
    {
        _repository = repository;
        _timeProvider = timeProvider;
        _walletTransaction = walletTransaction;
    }

    public Task<SpendCurrencyResult> Handle(SpendCurrencyCommand request, CancellationToken cancellationToken)
    {
        var playerId = new PlayerId(request.PlayerId);
        return _walletTransaction.RunAsync(playerId, async token =>
        {
            var profile = await _repository.GetByIdAsync(playerId, token)
                ?? throw new NotFoundException("Player", request.PlayerId);
            var succeeded = profile.TrySpendCurrency(_timeProvider.GetUtcNow(), request.Amount);

            if (succeeded)
                await _repository.SaveAsync(profile, token);

            return new SpendCurrencyResult(succeeded, PlayerProfileDto.FromDomain(profile));
        }, cancellationToken);
    }
}
