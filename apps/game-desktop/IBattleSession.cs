using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Order = SideBattleSession.Order;

internal interface IBattleSession
{
    TacticalCombatRuntimeDto View { get; }
    IReadOnlyList<TacticalCombatEventDto> Opening { get; }
    Task<TacticalCombatResponse> Send(Order command);
}
