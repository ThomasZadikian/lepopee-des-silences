using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Order = SideBattleSession.Order;

internal interface IBattleSession
{
    TacticalCombatRuntimeDto View { get; }
    IReadOnlyList<TacticalCombatEventDto> Opening { get; }
    Task<TacticalCombatResponse> Send(Order command);
}

// Native counterpart to hallSpatialBattleTransport.ts. The traversal owns persistence,
// scope and reward handling. A lost response must retry the exact same request.
internal sealed class SpatialBattleSession : IBattleSession
{
    private readonly Func<SpatialHallTurnOrder, CancellationToken, Task<SpatialHallTurnResult>> play;
    private readonly CancellationToken lifetime;
    private SpatialHallTurnOrder? pending;
    public SpatialHallBattleView Current { get; private set; }
    public TacticalCombatRuntimeDto View => Current.Combat!;
    public IReadOnlyList<TacticalCombatEventDto> Opening { get; }
    internal SpatialBattleSession(SpatialHallBattleView start, IReadOnlyList<TacticalCombatEventDto> opening,
        SpatialRunScope scope, SpatialRunHallCombatTurns turns, bool himlit, CancellationToken lifetime)
        : this(start, opening, (order, token) => himlit ? turns.PlayHimlitAsync(scope, order, token) : turns.PlayAsync(scope, order, token), lifetime)
    {
        if (scope.RunId != start.Run.Id) throw new ArgumentException("Traversée incohérente.");
    }
    internal SpatialBattleSession(SpatialHallBattleView start, IReadOnlyList<TacticalCombatEventDto> opening,
        Func<SpatialHallTurnOrder, CancellationToken, Task<SpatialHallTurnResult>> play, CancellationToken lifetime)
    {
        if (start.Combat?.Id != start.CombatId) throw new ArgumentException("Combat absent ou incohérent.");
        Current = start; Opening = opening; this.play = play; this.lifetime = lifetime;
    }
    public async Task<TacticalCombatResponse> Send(Order command)
    {
        lifetime.ThrowIfCancellationRequested();
        var action = command.Key switch
        {
            "pass" => SpatialHallTurnAction.EndTurn,
            "move" => SpatialHallTurnAction.Move,
            "flee" => SpatialHallTurnAction.Flee,
            "item" or "counter" => throw new ConflictException("Action indisponible ici."),
            _ => SpatialHallTurnAction.Skill
        };
        var order = new SpatialHallTurnOrder(pending?.RequestId ?? Guid.NewGuid(), Current.CombatId, Current.RunRevision,
            command.Actor, action, action == SpatialHallTurnAction.Skill ? command.Key : null, command.Target,
            command.Confirm, command.Register, command.Rank);
        if (pending != null && pending != order) throw new ConflictException("Réessaie la dernière commande en attente.");
        pending = order;
        var reply = await play(order, lifetime);
        lifetime.ThrowIfCancellationRequested();
        pending = null;
        if (reply.View is not { Combat: { } combat } next || next.Run.Id != Current.Run.Id ||
            next.CombatId != Current.CombatId || combat.Id != Current.CombatId || next.RunRevision < Current.RunRevision)
            throw new ConflictException($"Tour refusé ({reply.Status}).");
        Current = next;
        if (reply.Status is not (SpatialHallTurnStatus.Applied or SpatialHallTurnStatus.Replayed))
            throw new ConflictException("Tour actualisé. Choisis à nouveau ton action.");
        return new(next.Run, combat, reply.Logs ?? [], reply.Events);
    }
}
