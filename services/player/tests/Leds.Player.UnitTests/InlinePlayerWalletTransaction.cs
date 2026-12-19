using Leds.Player.Application.Abstractions;
using Leds.Player.Domain.Players;

namespace Leds.Player.UnitTests;

internal sealed class InlinePlayerWalletTransaction : IPlayerWalletTransaction
{
    public Task<TResult> RunAsync<TResult>(PlayerId playerId, Func<CancellationToken, Task<TResult>> mutate,
        CancellationToken cancellationToken) => mutate(cancellationToken);
}
