namespace Leds.GameEngine.Api.Middleware;

/// <summary>Closes gameplay while the Catalog has no published traversal content.</summary>
public static class TraversalAvailability
{
    private const string SuspensionMessage = "Les traversées sont temporairement suspendues pendant la reconstruction du catalogue.";

    public static WebApplication UseTraversalAvailability(this WebApplication app)
    {
        var enabled = app.Configuration.GetValue("CatalogContent:RunsEnabled", false);
        app.MapGet("/api/v2/traversal-availability", () => TypedResults.Ok(new
        {
            enabled,
            message = enabled ? null : SuspensionMessage
        }));

        if (!enabled)
        {
            app.Use(async (context, next) =>
            {
                if (!IsTraversalPath(context.Request.Path))
                {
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

    private static bool IsTraversalPath(PathString path) =>
        path.StartsWithSegments("/api/v2/runs", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/dev/v2/runs", StringComparison.OrdinalIgnoreCase) ||
        path.StartsWithSegments("/api/dev/v2/sandboxes", StringComparison.OrdinalIgnoreCase);
}
