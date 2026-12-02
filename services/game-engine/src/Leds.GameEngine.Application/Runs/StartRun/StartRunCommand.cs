using MediatR;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Application.DevTools;

namespace Leds.GameEngine.Application.Runs.StartRun;

/// <summary>
/// Starts the mandatory Story flow for an incomplete account, otherwise a selectable Difficulty N.
/// </summary>
public sealed record StartRunCommand(
    Guid PlayerId,
    int? DifficultyLevel = null,
    Guid? CharacterId = null,
    RunMode Mode = RunMode.Normal,
    MapPlaytestDraft? MapDraft = null) : IRequest<StartRunResponse>;
