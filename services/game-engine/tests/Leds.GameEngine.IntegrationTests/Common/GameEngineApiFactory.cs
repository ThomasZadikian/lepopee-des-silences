using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Generation;
using Leds.GameEngine.Infrastructure.Persistence;
using Leds.GameEngine.UnitTests.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Testcontainers.PostgreSql;

namespace Leds.GameEngine.IntegrationTests.Common;

[CollectionDefinition("GameEngineApi")]
public sealed class GameEngineApiCollection : ICollectionFixture<GameEngineApiFactory>;

public sealed class GameEngineApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string DevToolsToken = "integration-devtools-token";
    public const string TestRunSeed = "seed-integration-game-engine-v1";
    public const string TestAuthenticationScheme = "Test";
    public const string TestJwtSigningKey = "integration-only-signing-key-at-least-32-bytes";
    public static readonly Guid TestPlayerId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private PostgreSqlContainer? _container;
    private readonly SemaphoreSlim _resetLock = new(1, 1);

    public async Task InitializeAsync()
    {
        _container = new PostgreSqlBuilder("postgres:16")
            .Build();

        await _container.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        Dispose();
        _resetLock.Dispose();

        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }

    public new HttpClient CreateClient()
    {
        ResetDatabase();
        var client = base.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Developer");
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Authentication:Jwt:SigningKey", TestJwtSigningKey);

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:GameEngineDb"] = GetConnectionString(),
                ["CatalogGateway:BaseUrl"] = "http://catalog.test",
                ["PlayerGateway:BaseUrl"] = "http://player.test",
                ["CatalogContent:RunsEnabled"] = "true",
                ["HallSpatialRun:Enabled"] = "false",
                ["HallSpatialRun:CombatEnabled"] = "false",
                ["Outbox:DispatcherEnabled"] = "false",
                ["DevTools:Enabled"] = "true",
                ["DevTools:Token"] = DevToolsToken
            });
        });

        builder.ConfigureServices(services =>
        {
            // Historical contract tests use the archive harness only. Production DI always retires the Hall.
            services.RemoveAll<Leds.GameEngine.Application.DevTools.LegacyPalaceArchiveExecution>();
            services.AddSingleton(new Leds.GameEngine.Application.DevTools.LegacyPalaceArchiveExecution(true));
            Leds.GameEngine.Infrastructure.DependencyInjection.InfrastructureServiceCollectionExtensions.RegisterLegacyPalaceArchiveBossBehaviors(services);
            services.RemoveAll<ICatalogContentGateway>();
            services.RemoveAll<IPlayerRunSnapshotGateway>();
            services.RemoveAll<IPlayerProfileGateway>();
            services.RemoveAll<IRunGenerator>();

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthenticationScheme;
                    options.DefaultChallengeScheme = TestAuthenticationScheme;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                    TestAuthenticationScheme,
                    _ => { });

            services.AddSingleton<ICatalogContentGateway>(_ =>
            {
                var catalog = new StubCatalogContentGateway();
                // The Island requires a room-bound enemy, independent of the normal playlist.
                catalog.ActiveEnemyDefinitions =
                [
                    ..catalog.ActiveEnemyDefinitions,
                    new("developer.enemy.training-dummy", "Mannequin de test", "Mannequin",
                        "Guard", ["Memory"], 1, 1, 5, ["developer-island", "training-dummy"],
                        ["skill.basic.strike"], 1, Registre: "neutral",
                        BoundRoomKeys: ["room.developer-island.hub"])
                ];
                return catalog;
            });
            services.AddSingleton<DeterministicRunGenerator>();
            services.AddSingleton<IRunGenerator>(provider =>
                new FixedSeedRunGenerator(
                    provider.GetRequiredService<DeterministicRunGenerator>(),
                    TestRunSeed));
            services.AddSingleton<IPlayerRunSnapshotGateway, TestPlayerRunSnapshotGateway>();
            services.AddSingleton<IPlayerProfileGateway>(_ => new StubPlayerProfileGateway
            {
                Characters =
                [
                    new PlayerCharacterView(
                        TestPlayerId,
                        "character.player.self",
                        "Le Porteur",
                        [],
                        new PlayerCharacterStatsView(
                            MaxVitality: 1000,
                            AttackPower: 100,
                            Defense: 100,
                            StartingGuard: 0,
                            Speed: 20,
                            Initiative: 20,
                            Focus: 10,
                            Mana: 0,
                            Charge: 0),
                        MaxEquippedSkills: 8,
                        CharacterType: "Player")
                ]
            });
        });
    }

    private string GetConnectionString()
    {
        if (_container is null)
        {
            throw new InvalidOperationException("The PostgreSQL test container has not been started.");
        }

        return _container.GetConnectionString();
    }

    public void ResetDatabase()
    {
        _resetLock.Wait();

        try
        {
            using var scope = Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
            dbContext.Database.Migrate();
            dbContext.Database.ExecuteSqlRaw(
                """
                DO $$
                DECLARE table_record RECORD;
                BEGIN
                    FOR table_record IN
                        SELECT tablename
                        FROM pg_tables
                        WHERE schemaname = 'public'
                          AND tablename <> '__EFMigrationsHistory'
                    LOOP
                        EXECUTE 'TRUNCATE TABLE public.' || quote_ident(table_record.tablename) || ' CASCADE';
                    END LOOP;
                END $$;
                """);
        }
        finally
        {
            _resetLock.Release();
        }
    }
}

internal sealed class FixedSeedRunGenerator : IRunGenerator
{
    private readonly IRunGenerator _inner;
    private readonly string _seed;

    public FixedSeedRunGenerator(IRunGenerator inner, string seed)
    {
        _inner = inner;
        _seed = seed;
    }

    public string GeneratorVersion => _inner.GeneratorVersion;

    public string MarkovMatrixVersion => _inner.MarkovMatrixVersion;

    public string GenerateSeed() => _seed;

    public Task<Room> GenerateInitialRoomAsync(
        string seed,
        CancellationToken cancellationToken = default) =>
        _inner.GenerateInitialRoomAsync(seed, cancellationToken);

    public Task<Room> GenerateInitialRoomForWorldAsync(
        string seed,
        string worldKey,
        CancellationToken cancellationToken = default) =>
        _inner.GenerateInitialRoomForWorldAsync(seed, worldKey, cancellationToken);

    public Task<Room> GenerateNextRoomAsync(
        Run run,
        CancellationToken cancellationToken = default) =>
        _inner.GenerateNextRoomAsync(run, cancellationToken);

    public Task<Room> GenerateSpecificRoomAsync(
        Run run,
        CatalogRoomDefinition? destination,
        CancellationToken cancellationToken = default) =>
        _inner.GenerateSpecificRoomAsync(run, destination, cancellationToken);

    public Task<IReadOnlyList<UpcomingRoomPreview>> PreviewUpcomingRoomNamesAsync(
        Run run,
        CancellationToken cancellationToken = default) =>
        _inner.PreviewUpcomingRoomNamesAsync(run, cancellationToken);
}

public sealed class TestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public TestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["X-Test-Role"].ToString();
        if (string.IsNullOrWhiteSpace(role))
            return Task.FromResult(AuthenticateResult.NoResult());

        var playerId = Guid.TryParse(Request.Headers["X-Test-Player-Id"].ToString(), out var requestedPlayerId)
            ? requestedPlayerId
            : GameEngineApiFactory.TestPlayerId;
        var identity = new ClaimsIdentity(
            [new Claim("sub", playerId.ToString()), new Claim(ClaimTypes.Role, role)],
            Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}

public sealed class TestPlayerRunSnapshotGateway : IPlayerRunSnapshotGateway
{
    public Task<PlayerRunSnapshot> GetRunSnapshotAsync(
        Guid playerId,
        CancellationToken cancellationToken)
    {
        return Task.FromResult(new PlayerRunSnapshot(
            playerId,
            "Test Player",
            [new PlayerRunSnapshotCharacter(
                Guid.Parse("11111111-1111-1111-1111-111111111111"),
                "character.player.self",
                "Le Porteur",
                new PlayerRunSnapshotCharacterStats(
                    MaxVitality: 1000,
                    AttackPower: 100,
                    Defense: 100,
                    StartingGuard: 0,
                    Speed: 20,
                    Initiative: 20,
                    Focus: 10,
                    Mana: 0,
                    Charge: 0),
                [
                    new PlayerRunSnapshotCharacterSkill(
                        SkillDefinitionKey: "skill.basic.strike",
                        DisplayName: "Frappe",
                        SkillType: "Damage",
                        TargetingMode: "SingleEnemy",
                        EffectType: "Damage",
                        ManaCost: 0,
                        ChargeCost: 0,
                        BasePower: 10),
                    new PlayerRunSnapshotCharacterSkill(
                        SkillDefinitionKey: "skill.basic.guard",
                        DisplayName: "Garde",
                        SkillType: "Defense",
                        TargetingMode: "Self",
                        EffectType: "Guard",
                        ManaCost: 0,
                        ChargeCost: 0,
                        BasePower: 5)
                ])]));
    }
}
