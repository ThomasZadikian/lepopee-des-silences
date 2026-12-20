using System.Security.Claims;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Leds.GameEngine.Api.Middleware;

/// <summary>Marks an endpoint whose contract is suitable for spatial traversals.
/// Ownership is enforced here; future actions must also enforce their own engagement or proximity.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class AllowsSpatialRunAttribute(bool spatialOnly = false) : Attribute
{
    public bool SpatialOnly { get; } = spatialOnly;
}

/// <summary>Fail closed on legacy run routes before they reach handlers that can write rewards,
/// progress a room or call Player. A persisted spatial run remains protected after flag changes.</summary>
internal sealed class SpatialRunBoundary(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, GameEngineDbContext database)
    {
        if (!Guid.TryParse(context.Request.RouteValues["runId"]?.ToString(), out var runId) || runId == Guid.Empty)
        {
            await next(context);
            return;
        }

        // A lightweight indexed read. Walking and access checks must not reload the run aggregate.
        var target = await database.Runs.AsNoTracking()
            .Where(run => run.Id == runId && (run.Mode == nameof(RunMode.Normal) || run.ExplorationMode != (int)ExplorationMode.LegacyNode))
            .Select(run => new { run.PlayerId, run.ExplorationMode })
            .SingleOrDefaultAsync(context.RequestAborted);
        if (target is null)
        {
            await next(context);
            return;
        }

        context.Response.Headers.CacheControl = "no-store";
        if (!IsOwner(context.User, target.PlayerId))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        if (context.GetEndpoint()?.Metadata.GetMetadata<AllowsSpatialRunAttribute>() is { } access
            && (!access.SpatialOnly || target.ExplorationMode == (int)ExplorationMode.Spatial))
        {
            await next(context);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status409Conflict;
        await context.Response.WriteAsJsonAsync(new { code = "spatial_action_required" }, context.RequestAborted);
    }

    internal static bool IsOwner(ClaimsPrincipal user, Guid playerId) =>
        user.Identity?.IsAuthenticated == true
        && Guid.TryParse(user.FindFirstValue("sub") ?? user.FindFirstValue(ClaimTypes.NameIdentifier), out var subject)
        && playerId != Guid.Empty && subject == playerId;
}
