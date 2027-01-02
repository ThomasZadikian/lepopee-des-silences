using System.Security.Claims;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.StartRun;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Api.DevTools;

public static class DeveloperSandboxEndpointRouteBuilderExtensions
{
    public static IEndpointRouteBuilder MapDeveloperSandbox(this IEndpointRouteBuilder endpoints)
    {
        var environment = endpoints.ServiceProvider.GetRequiredService<IWebHostEnvironment>();
        var configuration = endpoints.ServiceProvider.GetRequiredService<IConfiguration>();
        var options = DevToolsOptions.FromConfiguration(configuration);

        if (!environment.IsDevelopment() || !options.Enabled)
            return endpoints;

        var group = endpoints
            .MapGroup("/api/dev/v2/sandboxes")
            .WithTags("Developer Sandbox")
            .RequireAuthorization(policy => policy.RequireRole("Developer", "Administrator"));

        group.MapGet("/current", GetCurrentAsync);
        group.MapPost("/reset", ResetAsync);
        if(endpoints.ServiceProvider.GetRequiredService<LegacyPalaceArchiveExecution>().Enabled)
            group.MapPost("/from-hall/{runId:guid}", StartFromHallAsync)
            .WithMetadata(new Middleware.AllowsSpatialRunAttribute(spatialOnly: true))
            .AddEndpointFilter(new DeveloperRunAccessFilter());
        return endpoints;
    }

    private static async Task<IResult> GetCurrentAsync(
        Guid characterId,
        ClaimsPrincipal user,
        IRunRepository repository,
        DeveloperCombatTrainingAccess trainingAccess,
        LegacyPalaceArchiveExecution archive,
        CancellationToken cancellationToken)
    {
        if (!TryGetPlayerId(user, out var playerId))
            return Results.Unauthorized();

        var mode = trainingAccess.Enabled ? RunMode.DeveloperCombatTraining : RunMode.DeveloperSandbox;
        var run = await repository.GetOpenByPlayerIdAsync(playerId, mode, cancellationToken);
        if (run?.PlayerSnapshot?.Characters.FirstOrDefault()?.CharacterId != characterId || run!=null&&!archive.Enabled&&DeveloperCombatTraining.ContainsRetiredPalace(run))
            run = null;

        return Results.Ok(new DeveloperSandboxResponse(run is null ? null : RunDto.FromDomain(run)));
    }

    private static async Task<IResult> ResetAsync(
        DeveloperSandboxRequest request,
        ClaimsPrincipal user,
        IRunRepository repository,
        IClock clock,
        ISender sender,
        IPlayerRunSnapshotGateway playerGateway,
        DeveloperCombatTrainingAccess trainingAccess,
        LegacyPalaceArchiveExecution archive,
        CancellationToken cancellationToken)
    {
        if (!TryGetPlayerId(user, out var playerId))
            return Results.Unauthorized();

        if (trainingAccess.Enabled)
        {
            var setup = request.Setup;
            var scenario = setup is null ? request.Scenario ?? "melee" : DeveloperCombatTraining.ConfigurationScenario;
            if (setup is not null)
            {
                if (request.Scenario is not null)
                    return Results.BadRequest(new { message = "Choisis une configuration ou un scénario, pas les deux." });
                if (DeveloperCombatTraining.ValidationError(setup,archive.Enabled) is { } error)
                    return Results.BadRequest(new { message = error });
            }
            else if (!DeveloperCombatTraining.AcceptsScenario(scenario))
                return Results.BadRequest(new { message = "Scénario d’atelier inconnu." });

            // Resolve ownership and build the replacement before changing the old training.
            var snapshot = await playerGateway.GetTrainingRunSnapshotAsync(playerId, cancellationToken);
            var character = snapshot.PlayerId == playerId
                ? snapshot.Characters.FirstOrDefault(character => character.CharacterId == request.CharacterId)
                : null;
            if (character is null || !DeveloperCombatTraining.IsPorteur(character))
                return Results.NotFound(new { message = "Porteur introuvable pour ce compte." });

            var run = DeveloperCombatTraining.Create(playerId, snapshot.DisplayName, character, scenario, clock.UtcNow, setup: setup,allowRetiredEnemies:archive.Enabled);
            var previousTraining = await repository.GetOpenByPlayerIdAsync(playerId,
                RunMode.DeveloperCombatTraining, cancellationToken);
            if (previousTraining is not null)
            {
                previousTraining.Abandon(clock.UtcNow);
                await repository.UpdateAsync(previousTraining, cancellationToken);
            }
            await repository.AddAsync(run, cancellationToken);
            var opening = DeveloperCombatTraining.Opening(run.RequireActiveTacticalCombat());
            return Results.Ok(new StartRunResponse(RunDto.FromDomain(run), opening is null ? null : [opening]));
        }

        if (request.Setup is not null)
            return Results.BadRequest(new { message = "Le combat d’essai configurable est fermé." });

        var existing = await repository.GetOpenByPlayerIdAsync(playerId, RunMode.DeveloperSandbox, cancellationToken);
        if (existing is not null)
        {
            existing.Abandon(clock.UtcNow);
            await repository.UpdateAsync(existing, cancellationToken);
        }

        var response = await sender.Send(new StartRunCommand(
            PlayerId: playerId, CharacterId: request.CharacterId, Mode: RunMode.DeveloperSandbox, ExplorationMode: ExplorationMode.LegacyNode), cancellationToken);
        return Results.Ok(response);
    }

    private static async Task<IResult> StartFromHallAsync(
        Guid runId, DeveloperTrainingSetup setup,
        ClaimsPrincipal user, IRunRepository repository, IClock clock,
        DeveloperCombatTrainingAccess trainingAccess, ICombatFactory combatFactory,
        ICatalogContentGateway catalog, ITacticalCombatFactory tacticalFactory,
        ITacticalEnemyTurnDriver enemyTurns, ICombatResolutionService resolution,
        CancellationToken cancellationToken)
    {
        if (!TryGetPlayerId(user, out var playerId)) return Results.Unauthorized();
        if (!trainingAccess.Enabled) return Results.NotFound();
        var source = await repository.GetByIdAsync(new RunId(runId), cancellationToken);
        var character = source?.PlayerSnapshot?.Characters.FirstOrDefault();
        if (source is null || source.PlayerId != playerId || character is null) return Results.NotFound();
        if (source.GetSpatialMerchantIntent() is not null || !DeveloperHallTraining.CanEnter(source, character.CharacterId))
            return Results.Conflict(new { message = "L’atelier est accessible depuis le Hall, hors combat et hors événement." });
        if (setup.HeroTalent is not null || setup.HeroicRank is not null || setup.ReinforcedParty)
            return Results.BadRequest(new { message = "L’équipe reprend les talents et caractéristiques de la traversée." });
        if (DeveloperCombatTraining.ValidationError(setup,allowRetiredEnemies:true) is { } error)
            return Results.BadRequest(new { message = error });

        var now = clock.UtcNow;
        var (run, combat, opening) = await DeveloperHallTraining.CreateAsync(source, setup,
            combatFactory, catalog, tacticalFactory, enemyTurns, now, cancellationToken);

        var previous = await repository.GetOpenByPlayerIdAsync(playerId, RunMode.DeveloperCombatTraining, cancellationToken);
        if (previous is not null)
        {
            previous.Abandon(now);
            await repository.UpdateAsync(previous, cancellationToken);
        }

        TacticalCombatRuntimeDto? terminal = null;
        if (combat.Status is CombatStatus.Completed or CombatStatus.Failed)
        {
            terminal = TacticalCombatRuntimeDto.FromDomain(combat, run: run);
            await resolution.ApplyOutcomeAsync(run, combat, now, cancellationToken);
        }
        await repository.AddAsync(run, cancellationToken);
        return Results.Ok(new StartRunResponse(RunDto.FromDomain(run), opening, terminal));
    }

    private static bool TryGetPlayerId(ClaimsPrincipal user, out Guid playerId)
    {
        var subject = user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(subject, out playerId);
    }
}

public sealed record DeveloperSandboxRequest(Guid CharacterId, string? Scenario = null, DeveloperTrainingSetup? Setup = null);
public sealed record DeveloperSandboxResponse(RunDto? Run);
