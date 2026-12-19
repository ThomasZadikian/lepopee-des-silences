using Leds.Player.Application.Abstractions;
using Leds.Player.Domain.Common;
using Leds.Player.Domain.Players;
using MediatR;

namespace Leds.Player.Application.Players.SpendCurrency;

public sealed record SpendCurrencyOnceCommand(Guid PlayerId, Guid PurchaseId, int Amount)
    : IRequest<SpendCurrencyOnceResult>;

/// <summary>RemainingBalance is the balance at this attempt's decision, not a balance query.</summary>
public sealed record SpendCurrencyOnceResult(bool Succeeded, int RemainingBalance);

public sealed class SpendCurrencyOnceCommandHandler(IPalaceShardPurchaseDebitStore store, TimeProvider timeProvider)
    : IRequestHandler<SpendCurrencyOnceCommand, SpendCurrencyOnceResult>
{
    public Task<SpendCurrencyOnceResult> Handle(SpendCurrencyOnceCommand request, CancellationToken cancellationToken)
    {
        if (request.PlayerId == Guid.Empty)
            throw new DomainException("Player id is required.");
        if (request.PurchaseId == Guid.Empty)
            throw new DomainException("Purchase id is required.");
        if (request.Amount <= 0)
            throw new DomainException("Currency amount must be positive.");

        return store.SpendOnceAsync(
            new PlayerId(request.PlayerId), request.PurchaseId, request.Amount,
            timeProvider.GetUtcNow(), cancellationToken);
    }
}
