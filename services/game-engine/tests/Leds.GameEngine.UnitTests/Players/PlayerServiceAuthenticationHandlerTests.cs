using System.Net;
using System.Security.Cryptography;
using FluentAssertions;
using Leds.GameEngine.Infrastructure.Players;
using Microsoft.Extensions.Options;

namespace Leds.GameEngine.UnitTests.Players;

public sealed class PlayerServiceAuthenticationHandlerTests
{
    private readonly string _key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Theory]
    [InlineData("/api/v2/internal/projections/run-outcomes", true)]
    [InlineData("/api/v2/players/123", false)]
    [InlineData("/api/v2/internal-looking-but-public", false)]
    public async Task Key_IsAddedOnlyForInternalPlayerRequests(string path, bool shouldAttachKey)
    {
        using var transport = new RecordingTransport();
        using var client = CreateClient(transport, _key);
        using var response = await client.GetAsync(path);

        transport.ServiceKey.Should().Be(shouldAttachKey ? _key : null);
    }

    [Fact]
    public async Task CrossOriginRequests_AreNeverGivenTheServiceKey()
    {
        using var transport = new RecordingTransport();
        using var client = CreateClient(transport, _key);

        using var response = await client.GetAsync("https://other.invalid/api/v2/internal/projections");

        transport.ServiceKey.Should().BeNull();
    }

    [Fact]
    public async Task MissingKey_PreventsSendingInternalRequests()
    {
        using var transport = new RecordingTransport();
        using var client = CreateClient(transport, null);

        var request = () => client.GetAsync("/api/v2/internal/projections");

        await request.Should().ThrowAsync<InvalidOperationException>();
        transport.RequestCount.Should().Be(0);
    }

    private static HttpClient CreateClient(RecordingTransport transport, string? key)
    {
        var handler = new PlayerServiceAuthenticationHandler(Options.Create(new PlayerGatewayOptions
        {
            BaseUrl = "http://player:8080",
            InternalServiceKey = key
        }))
        {
            InnerHandler = transport
        };

        return new HttpClient(handler) { BaseAddress = new Uri("http://player:8080") };
    }

    private sealed class RecordingTransport : HttpMessageHandler
    {
        public string? ServiceKey { get; private set; }

        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            ServiceKey = request.Headers.TryGetValues("X-Leds-Player-Service-Key", out var values)
                ? values.Single()
                : null;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
