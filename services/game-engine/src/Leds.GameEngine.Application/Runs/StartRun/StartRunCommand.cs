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

/// <summary>Development-only opt-in for trusted callers, not part of the public start request.</summary>
public sealed record SpatialRunStartup(bool Enabled);
