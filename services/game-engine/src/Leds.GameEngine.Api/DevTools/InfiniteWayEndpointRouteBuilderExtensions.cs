using System.Security.Cryptography;
using Leds.GameEngine.Application.Events.ResolveNodeEvent;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.Randomness;

namespace Leds.GameEngine.Api.DevTools;

public static class InfiniteWayEndpointRouteBuilderExtensions
{
    private const int MaxPathQueryLength = 280;

    public static void MapInfiniteWayPrototype(this WebApplication app)
    {
        // No persistence, account state or side effects. Not mapped outside local Development.
        if (!app.Environment.IsDevelopment())
            return;

        app.MapGet("/api/dev/v2/infinite-way", Replay);
        app.MapGet("/api/dev/v2/infinite-way/hall", ReplayHall);
    }

    private static async Task<IResult> ReplayHall(
        int? seed, string? path, ISeededRandomFactory randomFactory,
        ICatalogContentGateway catalog, CancellationToken cancellationToken)
    {
        if (path is { Length: > 128 } || (path is { Length: > 0 } && seed is null))
            return Results.BadRequest(new { message = "Indique une graine et un chemin du Hall valide." });

        var npcs = await catalog.ListNpcDefinitionsAsync(cancellationToken);
        var graph = npcs.FirstOrDefault(npc => npc.Key == "npc.majordome")?.DialogueGraph;
        if (graph is null)
            return Results.Problem("Le dialogue du Majordome n’est pas publié.", statusCode: 503);

        var pools = await catalog.ListRewardCursePoolsAsync(cancellationToken);
        var steps = string.IsNullOrEmpty(path) ? Array.Empty<string>() : path.Split(',');
        var snapshot = new InfiniteWayHall(randomFactory, graph, pools).Replay(
            seed ?? RandomNumberGenerator.GetInt32(1, int.MaxValue), steps);
        return snapshot is null
            ? Results.BadRequest(new { message = "Ce chemin n’existe pas dans le Hall." })
            : Results.Ok(snapshot);
    }

    private static async Task<IResult> Replay(
        int? seed, string? path, ISeededRandomFactory randomFactory,
        INodeEventResolverDispatcher eventDispatcher, ICatalogContentGateway catalog,
        CancellationToken cancellationToken)
    {
        if (path is { Length: > MaxPathQueryLength } || (path is { Length: > 0 } && seed is null))
            return Results.BadRequest(new { message = "Indique une graine et un chemin de sept étapes maximum." });

        var steps = string.IsNullOrEmpty(path) ? Array.Empty<string>() : path.Split(',');
        var matrix = EmotionalAffinityMatrixProjection.ToDomain(
            await catalog.GetEmotionalAffinityMatrixAsync(cancellationToken));
        var snapshot = new InfiniteWayPrototype(randomFactory, eventDispatcher, matrix).Replay(
            seed ?? RandomNumberGenerator.GetInt32(1, int.MaxValue), steps);

        return snapshot is null
            ? Results.BadRequest(new { message = "Ce chemin n’existe pas pour cette traversée." })
            : Results.Ok(snapshot);
    }
}
