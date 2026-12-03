using System.Security.Cryptography;
using Leds.GameEngine.Infrastructure.Generation.InfiniteWay;
using Leds.GameEngine.Infrastructure.Generation.Randomness;

namespace Leds.GameEngine.Api.DevTools;

public static class InfiniteWayEndpointRouteBuilderExtensions
{
    private const int MaxPathQueryLength = 180;

    public static void MapInfiniteWayPrototype(this WebApplication app)
    {
        // No persistence, account state or side effects. Not mapped outside local Development.
        if (app.Environment.IsDevelopment())
            app.MapGet("/api/dev/v2/infinite-way", Replay);
    }

    private static IResult Replay(int? seed, string? path, ISeededRandomFactory randomFactory)
    {
        if (path is { Length: > MaxPathQueryLength } || (path is { Length: > 0 } && seed is null))
            return Results.BadRequest(new { message = "Indique une graine et un chemin de cinq étapes maximum." });

        var steps = string.IsNullOrEmpty(path) ? Array.Empty<string>() : path.Split(',');
        var snapshot = new InfiniteWayPrototype(randomFactory).Replay(
            seed ?? RandomNumberGenerator.GetInt32(1, int.MaxValue), steps);

        return snapshot is null
            ? Results.BadRequest(new { message = "Ce chemin n’existe pas pour cette traversée." })
            : Results.Ok(snapshot);
    }
}
