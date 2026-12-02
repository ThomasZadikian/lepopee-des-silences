using System.Security.Claims;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.DevTools;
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

        group.MapGet("/current", async Task<IResult> (
            Guid characterId,
            ClaimsPrincipal user,
            IRunRepository repository,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetPlayerId(user, out var playerId))
                return Results.Unauthorized();

            var run = await repository.GetOpenByPlayerIdAsync(
                playerId,
                RunMode.DeveloperSandbox,
                cancellationToken);

            if (run?.PlayerSnapshot?.Characters.FirstOrDefault()?.CharacterId != characterId)
                run = null;

            return Results.Ok(new DeveloperSandboxResponse(
                run is null ? null : RunDto.FromDomain(run)));
        });

        group.MapPost("/reset", async Task<IResult> (
            DeveloperSandboxRequest request,
            ClaimsPrincipal user,
            IRunRepository repository,
            IClock clock,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetPlayerId(user, out var playerId))
                return Results.Unauthorized();

            var existing = await repository.GetOpenByPlayerIdAsync(
                playerId,
                RunMode.DeveloperSandbox,
                cancellationToken);
            if (existing is not null)
            {
                existing.Abandon(clock.UtcNow);
                await repository.UpdateAsync(existing, cancellationToken);
            }

            var response = await sender.Send(
                new StartRunCommand(
                    PlayerId: playerId,
                    DifficultyLevel: null,
                    CharacterId: request.CharacterId,
                    Mode: RunMode.DeveloperSandbox),
                cancellationToken);

            return Results.Ok(response);
        });

        group.MapPost("/map-playtest", async Task<IResult> (
            MapPlaytestRequest request,
            ClaimsPrincipal user,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!TryGetPlayerId(user, out var playerId))
                return Results.Unauthorized();
            if (request.CharacterId == Guid.Empty || request.Draft is null)
                return Results.BadRequest(new { message = "Un personnage et une carte sont requis." });

            var response = await sender.Send(new StartRunCommand(
                playerId, CharacterId: request.CharacterId, Mode: RunMode.DeveloperMapPlaytest,
                MapDraft: request.Draft), cancellationToken);
            return Results.Ok(response);
        });

        return endpoints;
    }

    private static bool TryGetPlayerId(ClaimsPrincipal user, out Guid playerId)
    {
        var subject = user.FindFirst("sub")?.Value ?? user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return Guid.TryParse(subject, out playerId);
    }
}

public sealed record MapPlaytestRequest(Guid CharacterId, MapPlaytestDraft? Draft);
public sealed record DeveloperSandboxRequest(Guid CharacterId);
public sealed record DeveloperSandboxResponse(RunDto? Run);
