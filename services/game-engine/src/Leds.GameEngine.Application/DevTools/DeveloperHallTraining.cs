using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.DevTools;

/// <summary>Recognises obsolete training identities for migration protection only.</summary>
public static class DeveloperHallTraining
{
    // A training seed already identifies the exercise. Keep the return route with
    // that identity so page refreshes do not need a browser-only breadcrumb.
    private const string SeedPrefix = "developer-hall-training-v1:";

    public static Guid? SourceRunId(Run run) =>
        run.Mode == RunMode.DeveloperCombatTraining
        && run.Seed.StartsWith(SeedPrefix, StringComparison.Ordinal)
        && Guid.TryParseExact(run.Seed.AsSpan(SeedPrefix.Length), "N", out var sourceId)
            ? sourceId : null;

}
