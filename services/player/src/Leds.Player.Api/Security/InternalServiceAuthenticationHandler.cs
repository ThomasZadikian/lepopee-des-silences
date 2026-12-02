using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Leds.Player.Api.Security;

public sealed class InternalServiceAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PlayerInternalService";
    private const string ServiceKeyHeader = "X-Leds-Player-Service-Key";

    private readonly byte[]? _expectedKey = DecodeServiceKey(configuration["Authentication:InternalServiceKey"]);

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (_expectedKey is null)
            return Task.FromResult(AuthenticateResult.Fail("Internal service authentication is not configured."));

        if (!Request.Headers.TryGetValue(ServiceKeyHeader, out var values) || values.Count == 0)
            return Task.FromResult(AuthenticateResult.NoResult());

        Span<byte> suppliedKey = stackalloc byte[32];
        if (values.Count != 1
            || values[0] is not { Length: 44 } value
            || !Convert.TryFromBase64String(value, suppliedKey, out var length)
            || length != suppliedKey.Length
            || !CryptographicOperations.FixedTimeEquals(_expectedKey, suppliedKey))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid internal service credentials."));
        }

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "Game Engine")], SchemeName);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    private static byte[]? DecodeServiceKey(string? value)
    {
        if (value is not { Length: 44 })
            return null;

        var bytes = new byte[32];
        return Convert.TryFromBase64String(value, bytes, out var length) && length == bytes.Length
            ? bytes
            : null;
    }
}
