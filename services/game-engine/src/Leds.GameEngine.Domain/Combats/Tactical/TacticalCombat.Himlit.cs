using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public static bool IsHallHimlit(Combatant actor) => actor.SourceDefinitionKey == Run.HallExitGuardEnemyKey;

    public sealed record HallRewriteImpact(Guid TargetId, int VitalityDelta);

    public sealed record HallRewriteStep(IReadOnlyList<CounterGuardRankChange> Moves, IReadOnlyList<HallRewriteImpact> Impacts);

    public sealed record HallRewriteResult(IReadOnlyList<HallRewriteStep> Steps, IReadOnlyList<HallRewriteImpact> Wave);

    public HallRewriteResult ResolveHallHimlit()
    {
        EnsureActive();
        if (ActiveCombatantId is not { } current || !_enemies.Any(enemy => enemy.Id.Value == current && IsHallHimlit(enemy)))
            throw new DomainException("Only the Hall guardian can resolve the scripted duel.");
        var state = BitConverter.ToUInt32(Id.Value.ToByteArray());
        var steps = new List<HallRewriteStep>();
        while (true)
        {
            var moves = new List<CounterGuardRankChange>();
            var impacts = new List<HallRewriteImpact>();
            foreach (var ally in _allies)
            {
                var tenth = ally.MaxVitality / 10 + (ally.MaxVitality % 10 == 0 ? 0 : 1);
                var loss = Math.Min(tenth, ally.CurrentVitality - tenth);
                if (loss <= 0) continue;
                var position = _positions[ally.Id.Value];
                state = unchecked(state * 1664525u + 1013904223u);
                var rank = (SideBattleRank)(((int)position.Rank + (int)(1u + (state >> 31))) % 3);
                _positions[ally.Id.Value] = position with { Rank = rank };
                moves.Add(new(ally.Id.Value, position.Rank, rank));
                ally.ApplyVitalityDamage(loss);
                impacts.Add(new(ally.Id.Value, loss));
            }
            if (moves.Count == 0) break;
            steps.Add(new(moves, impacts));
        }

        var wave = new List<HallRewriteImpact>();
        foreach (var ally in _allies)
        {
            var loss = ally.CurrentVitality - 1;
            if (ally.IsDefeated) ally.Revive(1);
            else if (loss > 0) ally.ApplyVitalityDamage(loss);
            wave.Add(new(ally.Id.Value, loss));
        }
        MarkActiveCombatantActed();
        _activeIndex = -1;
        Status = CombatStatus.ScriptedDefeat;
        return new(steps, wave);
    }
}
