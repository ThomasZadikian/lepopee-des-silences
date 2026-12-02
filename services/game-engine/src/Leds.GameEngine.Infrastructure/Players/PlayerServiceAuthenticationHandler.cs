using Microsoft.Extensions.Options;

namespace Leds.GameEngine.Infrastructure.Players;

internal sealed class PlayerServiceAuthenticationHandler(
    IOptions<PlayerGatewayOptions> options) : DelegatingHandler
{
    private const string InternalPath = "/api/v2/internal";
    private const string ServiceKeyHeader = "X-Leds-Player-Service-Key";

    private readonly PlayerGatewayOptions _options = options.Value;

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Remove(ServiceKeyHeader);

        if (request.RequestUri is { IsAbsoluteUri: true } uri
            && (string.Equals(uri.AbsolutePath, InternalPath, StringComparison.OrdinalIgnoreCase)
                || uri.AbsolutePath.StartsWith(InternalPath + "/", StringComparison.OrdinalIgnoreCase))
            && Uri.Compare(uri, new Uri(_options.BaseUrl), UriComponents.SchemeAndServer,
                UriFormat.UriEscaped, StringComparison.OrdinalIgnoreCase) == 0)
        {
            Span<byte> decodedKey = stackalloc byte[32];
            if (_options.InternalServiceKey is not { Length: 44 } key
                || !Convert.TryFromBase64String(key, decodedKey, out var length)
                || length != decodedKey.Length)
            {
                throw new InvalidOperationException("PlayerGateway:InternalServiceKey must be a base64-encoded 32-byte key.");
            }

            request.Headers.Add(ServiceKeyHeader, key);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
