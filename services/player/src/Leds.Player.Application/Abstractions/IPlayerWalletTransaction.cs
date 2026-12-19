using Leds.Player.Domain.Players;

namespace Leds.Player.Application.Abstractions;

/// <summary>Serializes wallet mutations against all other money changes for this account.</summary>
public interface IPlayerWalletTransaction
{
    Task<TResult> RunAsync<TResult>(PlayerId playerId, Func<CancellationToken, Task<TResult>> mutate,
        CancellationToken cancellationToken);
}
