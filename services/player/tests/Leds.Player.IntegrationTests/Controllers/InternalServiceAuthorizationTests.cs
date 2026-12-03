using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Leds.Player.Application.Abstractions;
using Leds.Player.Domain.Players;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Leds.Player.IntegrationTests.Controllers;

public sealed class InternalServiceAuthorizationTests
{
    private static readonly string OfferingStatusPath =
        $"/api/v2/internal/players/{Guid.NewGuid():D}/npcs/test/offerings/test/claimed";

    private readonly string _playerSigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
    private readonly string _serviceKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public async Task InternalControllers_RequireServiceCredentials()
    {
        using var factory = CreateFactory(new MissingPlayerRepository());
        using var client = CreateClient(factory);

        using var read = await client.GetAsync(OfferingStatusPath);
        using var projection = await client.PostAsJsonAsync(
            "/api/v2/internal/projections/run-outcomes", new { });

        read.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        projection.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task IncorrectServiceCredentials_AreRejected()
    {
        var repository = new MissingPlayerRepository();
        using var factory = CreateFactory(repository);
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, OfferingStatusPath);
        request.Headers.Add("X-Leds-Player-Service-Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        repository.ReadCount.Should().Be(0);
    }

[Fact]
    public async Task PlayerAccessToken_DoesNotGrantServiceAccess()
    {
        var repository = new MissingPlayerRepository();
        using var factory = CreateFactory(repository);
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, OfferingStatusPath);

        var token = new JwtSecurityToken(
            issuer: "leds-player",
            audience: "leds-game-client",
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_playerSigningKey)),
                SecurityAlgorithms.HmacSha256));
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", new JwtSecurityTokenHandler().WriteToken(token));

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        repository.ReadCount.Should().Be(0);
    }

    [Fact]
    public async Task CorrectServiceCredentials_ReachTheReadOnlyHandler()
    {
        var repository = new MissingPlayerRepository();
        using var factory = CreateFactory(repository);
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, OfferingStatusPath);
        request.Headers.Add("X-Leds-Player-Service-Key", _serviceKey);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        repository.ReadCount.Should().Be(1);
    }

    [Fact]
    public async Task ValidServiceCredentialsDoNotBypassRequiredRequestFields()
    {
        var repository = new MissingPlayerRepository();
        using var factory = CreateFactory(repository);
        using var client = CreateClient(factory);
        client.DefaultRequestHeaders.Add("X-Leds-Player-Service-Key", _serviceKey);

        using var response = await client.PostAsJsonAsync(
            "/api/v2/internal/projections/run-outcomes", new
            {
                EventId = Guid.NewGuid(),
                Type = "RunFailedIntegrationEvent",
                EventVersion = "v1",
                PayloadJson = "{}"
            });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        repository.ReadCount.Should().Be(0);
    }

    private WebApplicationFactory<Program> CreateFactory(MissingPlayerRepository repository) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:InternalServiceKey"] = _serviceKey,
                    ["Authentication:Jwt:SigningKey"] = _playerSigningKey
                }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPlayerProfileRepository>();
                services.AddSingleton<IPlayerProfileRepository>(repository);
            });
        });

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

    private sealed class MissingPlayerRepository : IPlayerProfileRepository
    {
        private int _readCount;

        public int ReadCount => _readCount;

        public Task<PlayerProfile?> GetByIdAsync(PlayerId id, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _readCount);
            return Task.FromResult<PlayerProfile?>(null);
        }

        public Task SaveAsync(PlayerProfile profile, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
