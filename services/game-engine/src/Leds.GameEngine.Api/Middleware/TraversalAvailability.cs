using System.Security.Claims;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Api.Middleware;

/// <summary>Closes campaign gameplay when no content is published; makes only owned local training available.</summary>
public static class TraversalAvailability
{
    private const string SuspensionMessage = "Les traversées sont temporairement suspendues pendant la reconstruction du catalogue.";

    public static WebApplication UseTraversalAvailability(this WebApplication app)
    {
        var enabled = app.Configuration.GetValue("CatalogContent:RunsEnabled", false);
        var hallCombatLoop = enabled && app.Configuration.GetValue("CatalogContent:PublishHallCombatLoop", false);
        var training = app.Services.GetRequiredService<DeveloperCombatTrainingAccess>().Enabled;
        app.MapGet("/api/v2/traversal-availability", () => TypedResults.Ok(new
        {
            enabled,
            hallCombatLoop,
            developerTrainingEnabled = training,
            message = enabled ? null : SuspensionMessage
        }));

        if (!enabled)
        {
            app.Use(async (context, next) =>
            {
                var request = context.Request;
                if (!IsTraversalPath(request.Path) || (training && IsTrainingLobby(request)))
                {
                    await next(context);
                    return;
                }

                if (training && TryGetTrainingRunId(request, out var runId))
                {
                    var subject = context.User.FindFirstValue("sub") ?? context.User.FindFirstValue(ClaimTypes.NameIdentifier);
                    if (context.User.Identity?.IsAuthenticated != true || !Guid.TryParse(subject, out var playerId))
                    {
                        await Results.Unauthorized().ExecuteAsync(context);
                        return;
                    }

                    if (!context.User.IsInRole("Developer") && !context.User.IsInRole("Administrator"))
                    {
                        await Results.Forbid().ExecuteAsync(context);
                        return;
                    }

                    var repository = context.RequestServices.GetRequiredService<IRunRepository>();
                    var run = await repository.GetByIdAsync(new RunId(runId), context.RequestAborted);
                    if (run is null || run.PlayerId != playerId || !DeveloperCombatTraining.IsTraining(run))
                    {
                        await Results.NotFound().ExecuteAsync(context);
                        return;
                    }

                    if (run.Status != RunStatus.Active && !HttpMethods.IsGet(request.Method))
                    {
                        await Results.Conflict().ExecuteAsync(context);
                        return;
                    }

                    await next(context);
                    return;
                }

                await Results.Problem(
                    title: SuspensionMessage,
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    extensions: new Dictionary<string, object?> { ["code"] = "traversals_suspended" })
                    .ExecuteAsync(context);
            });
        }

        return app;
    }

    private static bool IsTrainingLobby(HttpRequest request) =>
        (HttpMethods.IsGet(request.Method) && request.Path.Equals("/api/dev/v2/sandboxes/current"))
        || (HttpMethods.IsPost(request.Method) && request.Path.Equals("/api/dev/v2/sandboxes/reset"));

    private static bool TryGetTrainingRunId(HttpRequest request, out Guid runId)
    {
        runId = Guid.Empty;
        if (!request.Path.StartsWithSegments("/api/v2/runs", StringComparison.OrdinalIgnoreCase, out var tail))
            return false;

        var segments = (tail.Value ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || !Guid.TryParse(segments[0], out runId))
            return false;

        return (HttpMethods.IsGet(request.Method)
                && (segments.Length == 1 || (segments.Length == 2 && segments[1].Equals("tactical-combat", StringComparison.OrdinalIgnoreCase))))
            || (HttpMethods.IsPost(request.Method) && segments.Length == 3
                && segments[1].Equals("tactical-combat", StringComparison.OrdinalIgnoreCase)
                && segments[2].ToLowerInvariant() is "rank" or "skill" or "counter-guard" or "end-turn");
    }

    private static bool IsTraversalPath(PathString path) =>
        path.StartsWithSegments("/api/v2/runs", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/dev/v2/runs", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/dev/v2/sandboxes", StringComparison.OrdinalIgnoreCase);
}
