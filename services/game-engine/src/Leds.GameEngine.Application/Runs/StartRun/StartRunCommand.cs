using MediatR;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.StartRun;

/// <summary>
/// Starts the mandatory Story flow for an incomplete account, otherwise a selectable Difficulty N.
/// </summary>
public sealed record StartRunCommand(
    Guid PlayerId,
    int? DifficultyLevel = null,
    Guid? CharacterId = null,
    RunMode Mode = RunMode.Normal,
    ExplorationMode ExplorationMode = default) : IRequest<StartRunResponse>;

/// <summary>Server-owned policy for development builds; never controlled by the public request body.</summary>
public sealed record SpatialRunStartup(bool Enabled, bool DefaultForNewRuns = false, bool CombatEnabled = false)
{
    public ExplorationMode MenuStartMode => Enabled && DefaultForNewRuns
        ? ExplorationMode.Spatial : ExplorationMode.LegacyNode;
}
