namespace Leds.Player.Application.Abstractions;

public interface ICompromisedPasswordChecker
{
    Task<bool> IsCompromisedAsync(string password, CancellationToken cancellationToken);
}
