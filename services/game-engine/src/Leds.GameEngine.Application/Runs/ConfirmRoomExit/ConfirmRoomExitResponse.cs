using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.Dtos;

namespace Leds.GameEngine.Application.Runs.ConfirmRoomExit;

public sealed record ConfirmRoomExitResponse(
    RunDto Run,
    TacticalCombatRuntimeDto? TacticalCombat = null,
    IReadOnlyList<TacticalCombatEventDto>? TacticalEvents = null,
    bool HallExitGuardStarted = false);
