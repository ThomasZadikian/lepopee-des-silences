using Leds.GameEngine.Application.Runs.TacticalCombat;
using FluentValidation;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Common.Behaviors;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Events.ChoiceResolvers;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Leds.GameEngine.Application.Events.Npcs;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Application.Events.Resolvers;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Application.Players;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Application.Runs.Spatial;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Leds.GameEngine.Application.DependencyInjection;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddGameEngineApplication(this IServiceCollection services)
    {
        var applicationAssembly = typeof(StartRunCommand).Assembly;

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssembly(applicationAssembly);
        });

        services.TryAddSingleton(new SpatialRunStartup(true, CombatEnabled: true));
        services.AddValidatorsFromAssembly(applicationAssembly);
        services.AddScoped<SpatialHallPreviewService>();
        services.AddScoped<SpatialRunHallNavigation>();
        services.AddScoped<SpatialRunHallDeparture>();
        services.AddScoped<SpatialRunHallCrackedTray>();
        services.AddScoped<SpatialRunHallCaches>();
        services.AddScoped<SpatialRunPalaceDiscovery>();
        services.AddScoped<SpatialRunPalaceChoices>();
        services.AddScoped<SpatialRunHallGroundLoot>();
        services.AddScoped<SpatialRunHallMerchant>();
        services.AddScoped<SpatialRunHallEncounterPreview>();
        services.AddScoped<ISpatialHallWatcherCombatPreparation, SpatialHallWatcherCombatPreparation>();
        services.AddScoped<SpatialRunHallCombatStart>();
        services.AddScoped<SpatialRunHallCombatTurns>();
        services.AddScoped<SpatialRunHallCombatRewards>();
        services.AddScoped<SpatialRunHallRest>();
        services.AddScoped<SpatialRunHallGate>();
        services.AddScoped<SpatialRunHallHimlitStart>();
        services.AddScoped<ISpatialHallHimlitCombatPreparation, SpatialHallHimlitCombatPreparation>();
        services.AddScoped<UseTacticalSkillCommandHandler>();
        services.AddScoped<EndTacticalTurnCommandHandler>();
        services.AddScoped<FleeSideBattleCommandHandler>();
        services.AddScoped<MoveSideBattleRankCommandHandler>();
        services.TryAddSingleton<TimeProvider>(TimeProvider.System);

        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        services.AddScoped<INodeEventResolverDispatcher, NodeEventResolverDispatcher>();

        services.AddScoped<INodeEventResolver, CombatNodeEventResolver>();
        services.AddScoped<INodeEventResolver, ItemNodeEventResolver>();
        services.AddScoped<INodeEventResolver, NpcNodeEventResolver>();
        services.AddScoped<INodeEventResolver, RestNodeEventResolver>();
        services.AddScoped<INodeEventResolver, MerchantNodeEventResolver>();
        services.AddScoped<INodeEventResolver, CurseNodeEventResolver>();
        services.AddScoped<INodeEventResolver, MemoryNodeEventResolver>();
        services.AddScoped<INodeEventResolver, RoomBossNodeEventResolver>();
        services.AddScoped<INodeEventResolver, FinalBossNodeEventResolver>();
        services.AddScoped<ICurrentEventChoiceResolverDispatcher, CurrentEventChoiceResolverDispatcher>();
        services.AddScoped<ICurrentEventChoiceResolver, NpcEventChoiceResolver>();
        services.AddScoped<INpcDialogueChoiceResolver, NpcEventChoiceResolver>();
        services.AddScoped<ICurrentEventChoiceResolver, MerchantEventChoiceResolver>();
        services.AddScoped<ICurrentEventChoiceResolver, CurseEventChoiceResolver>();
        services.AddScoped<ICurrentEventChoiceRequirementResolver, CurrentEventChoiceRequirementResolver>();
        services.AddSingleton<INpcEncounterSelector, NpcEncounterSelector>();
        services.AddSingleton<ICombatRiskProfileResolver, CombatRiskProfileResolver>();
        services.AddScoped<IAmbientPalaceLawPromulgator, AmbientPalaceLawPromulgator>();
        services.AddScoped<EnemyLootRewardBuilder>();
        services.AddScoped<GroundLootBuilder>();
        services.AddScoped<RewardOfferFactory>();
        services.AddScoped<PlayerSkillMerger>();
        services.AddScoped<PlayerStatMerger>();
        services.AddScoped<SkillArchetypeGate>();
        services.AddSingleton<ICombatFactory, CombatFactory>();
        services.AddSingleton<Combats.Tactical.ITacticalCombatFactory, Combats.Tactical.TacticalCombatFactory>();
        services.AddScoped<Combats.Tactical.ITacticalEnemyTurnDriver, Combats.Tactical.TacticalEnemyTurnDriver>();
        services.AddScoped<IDevToolsRunDebugService, DevToolsRunDebugService>();
        services.AddScoped<ICombatResolutionService, CombatResolutionService>();
        services.AddScoped<Runs.ConfirmRoomExit.HallExitGuardEncounter>();

        return services;
    }
}
