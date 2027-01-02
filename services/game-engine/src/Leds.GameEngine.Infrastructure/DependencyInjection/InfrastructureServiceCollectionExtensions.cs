using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.EnemyTurns;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Application.Combats.Typing;
using Leds.GameEngine.Application.Effects;
using Leds.GameEngine.Application.Events.Ports;
using Leds.GameEngine.Application.Events.Resolution;
using Leds.GameEngine.Application.Markov;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.RoomMaps;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Selection.Ports;
using Leds.GameEngine.Domain.Markov;
using Leds.GameEngine.Domain.Selection;
using Leds.GameEngine.Infrastructure.Catalog;
using Leds.GameEngine.Infrastructure.Combats;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Combats.EncounterDrafts;
using Leds.GameEngine.Infrastructure.Events.Resolution;
using Leds.GameEngine.Infrastructure.Generation;
using Leds.GameEngine.Infrastructure.Generation.Randomness;
using Leds.GameEngine.Infrastructure.Generation.RoomMaps;
using Leds.GameEngine.Infrastructure.Generation.Spatial;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Bosses;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Reachability;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Themes;
using Leds.GameEngine.Infrastructure.Generation.Rooms.Types;
using Leds.GameEngine.Infrastructure.Markov;
using Leds.GameEngine.Infrastructure.Outbox;
using Leds.GameEngine.Infrastructure.Persistence;
using Leds.GameEngine.Infrastructure.Persistence.Repositories;
using Leds.GameEngine.Infrastructure.Players;
using Leds.GameEngine.Infrastructure.Rewards;
using Leds.GameEngine.Infrastructure.Selection;
using Leds.SharedBuildingBlocks.Time;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Leds.GameEngine.Infrastructure.DependencyInjection;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddGameEngineInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IClock, SystemClock>();

        services.AddDbContext<GameEngineDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("GameEngineDb")));

        services.AddScoped<IRunRepository, EfRunRepository>();
        services.AddScoped<ISpatialHallPreviewStore, EfSpatialHallPreviewStore>();
        services.AddScoped<ISpatialRunHallStore, EfSpatialRunHallStore>();
        services.AddScoped<EfSpatialRunCombatTransaction>();
        services.AddScoped<ISpatialRunCombatTransaction>(sp => sp.GetRequiredService<EfSpatialRunCombatTransaction>());
        services.AddScoped<ISpatialRunPalaceTransaction>(sp => sp.GetRequiredService<EfSpatialRunCombatTransaction>());
        services.AddScoped<ISpatialRunHallDepartureTransaction, EfSpatialRunHallDepartureTransaction>();
        services.AddSingleton<ISpatialHallPreviewLayout>(_ => new SpatialHallPreviewLayout());
        services.AddSingleton<SpatialPalierLayout>();
        services.AddSingleton<ISpatialPalaceLayout, SpatialPalaceLayout>();
        services.AddSingleton<ISpatialRunPalierLayout>(sp => sp.GetRequiredService<SpatialPalierLayout>());
        services.AddSingleton<ISpatialRunPalierArrivalPreparation>(sp => sp.GetRequiredService<SpatialPalierLayout>());
        services.AddScoped<IRewardOfferRepository, EfRewardOfferRepository>();
        services.AddScoped<ISelectionDecisionRepository, EfSelectionDecisionRepository>();

        services.AddSingleton<ISeededRandomFactory, SeededRandomFactory>();

        services.AddSingleton<IMarkovTransitionTraceSink, NullMarkovTransitionTraceSink>();
        services.AddSingleton<DeterministicMarkovSampler>();
        services.AddSingleton<MarkovTransitionResolver>();
        services.AddSingleton<IRoomTypeMarkovMatrixProvider, StaticRoomTypeMarkovMatrixProvider>();
        services.AddSingleton<IRoomTypeResolver, MarkovRoomTypeResolver>();
        services.AddSingleton<ICatalogRoomTypeResolver, CatalogMarkovRoomTypeResolver>();
        services.AddSingleton<IRoomReachabilitySelector, RoomReachabilitySelector>();
        services.AddSingleton<IRoomThemeResolver, RoomThemeResolver>();
        services.AddSingleton<IRoomBossProfileResolver, RoomBossProfileResolver>();

        services.AddSingleton<IRunGenerator, DeterministicRunGenerator>();

        services.AddSingleton<IRoomTypeGenerationProfileProvider, HardcodedRoomTypeGenerationProfileProvider>();

        services.Configure<CatalogGatewayOptions>(
            configuration.GetSection(CatalogGatewayOptions.SectionName));

        services.AddHttpClient<ICatalogContentGateway, HttpCatalogContentGateway>(
            (serviceProvider, client) =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<CatalogGatewayOptions>>()
                    .Value;

                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = options.Timeout;
            });

        services.Configure<PlayerGatewayOptions>(
            configuration.GetSection(PlayerGatewayOptions.SectionName));
        services.AddTransient<PlayerServiceAuthenticationHandler>();

        services.AddHttpClient<IPlayerRunSnapshotGateway, HttpPlayerRunSnapshotGateway>(
            (serviceProvider, client) =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<PlayerGatewayOptions>>()
                    .Value;

                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = options.Timeout;
            });

        // Registered as itself (not as IPlayerProfileGateway) so it can be wrapped below by
        // EquipmentAwarePlayerProfileGateway, which enriches every returned PlayerProfileView
        // with equipped items' stat bonuses — the same computation combat uses (PlayerStatMerger)
        // — instead of the raw base stat block HttpPlayerProfileGateway gets from player-service.
        services.AddHttpClient<HttpPlayerProfileGateway>(
            (serviceProvider, client) =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<PlayerGatewayOptions>>()
                    .Value;

                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = options.Timeout;
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<PlayerServiceAuthenticationHandler>();

        services.AddScoped<ISpatialHallCurrencyDebit>(scope => scope.GetRequiredService<HttpPlayerProfileGateway>());
        services.AddScoped<IPlayerProfileGateway>(serviceProvider =>
            new EquipmentAwarePlayerProfileGateway(
                serviceProvider.GetRequiredService<HttpPlayerProfileGateway>(),
                serviceProvider.GetRequiredService<PlayerSkillMerger>(),
                serviceProvider.GetRequiredService<PlayerStatMerger>()));

        RegisterOutbox(services, configuration);

        services.AddSingleton<IEventContentResolver, EventContentResolver>();

        services.AddSingleton<IEventContentResolutionStrategy, CombatEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, RoomBossEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, ItemEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, PalaceLawEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, NpcEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, RestEventContentResolutionStrategy>();
        services.AddSingleton<IEventContentResolutionStrategy, MerchantEventContentResolutionStrategy>();


        services.AddSingleton<ICombatantTypeProfileProvider, EmotionalTypeProfileProvider>();
        services.AddSingleton<ICombatSkillEffectResolver, CombatSkillEffectResolver>();
        // No retired boss profiles are registered; future bosses use the generic behavior interface.
        services.AddSingleton<IEncounterCompositionPolicy, EncounterCompositionPolicy>();
        services.AddSingleton<CombatEncounterDraftGenerator>();
        services.AddSingleton<ICombatEncounterDraftGenerator>(provider => provider.GetRequiredService<CombatEncounterDraftGenerator>());
        services.AddSingleton<IHallEncounterPreviewProvider>(provider => provider.GetRequiredService<CombatEncounterDraftGenerator>());

        services.AddSingleton<DeterministicWeightedSelector>();

        services.AddSingleton<IRuntimeEffectResolver, RuntimeEffectResolver>();

        return services;
    }

    private static void RegisterOutbox(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<Persistence.Outbox.IEfOutboxWriter, Persistence.Outbox.EfOutboxWriter>();
        services.AddScoped<Application.Abstractions.IOutboxWriter, Persistence.Outbox.EfOutboxWriter>();

        services.AddHttpClient<IPlayerProjectionClient, HttpPlayerProjectionClient>(
            (serviceProvider, client) =>
            {
                var options = serviceProvider
                    .GetRequiredService<IOptions<PlayerGatewayOptions>>()
                    .Value;

                client.BaseAddress = new Uri(options.BaseUrl);
                client.Timeout = TimeSpan.FromSeconds(30);
            })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
            .AddHttpMessageHandler<PlayerServiceAuthenticationHandler>();

        var outboxEnabled = configuration.GetValue<bool>("Outbox:DispatcherEnabled", true);

        if (outboxEnabled)
        {
            services.AddHostedService<GameEngineOutboxDispatcherHostedService>();
        }
    }

}
