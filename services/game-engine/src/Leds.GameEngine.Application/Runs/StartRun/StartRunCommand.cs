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
    ExplorationMode ExplorationMode = ExplorationMode.Spatial) : IRequest<StartRunResponse>;

/// <summary>Spatial services available to the running host.</summary>
public sealed record SpatialRunStartup(bool Enabled, bool CombatEnabled = false);
