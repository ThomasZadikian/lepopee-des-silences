using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Application.Combats.Tactical;

public sealed partial class TacticalEnemyTurnDriver
{
    private static IReadOnlyList<TacticalCombatEventDto> RewriteHallDuel(
        Domain.Combats.Tactical.TacticalCombat combat, Combatant actor)
    {
        const string key = "skill.hall.himlit.rewrite";
        const string name = "Réécriture infinie";
        var script = combat.ResolveHallHimlit();
        TacticalCombatEventDto Cue(string kind, IReadOnlyList<TacticalImpactDto>? impacts = null) =>
            new(kind, actor.Id.Value, actor.DisplayName, key, name, null, impacts ?? []);
        TacticalImpactDto Impact(Domain.Combats.Tactical.TacticalCombat.HallRewriteImpact value) =>
            new(value.TargetId, value.VitalityDelta, false);
        var events = new List<TacticalCombatEventDto> { Cue("HimlitRewriteStart") };
        if (script.Steps.Count == 0) events.Add(Cue("HimlitRewriteDistortion"));
        foreach (var step in script.Steps)
            events.Add(Cue("HimlitRewriteDistortion", step.Impacts.Select(Impact).ToArray())
                with { RankChanges = step.Moves.Select(TacticalRankChangeDto.FromDomain).ToArray() });
        events.Add(Cue("HimlitRewriteDialogue"));
        events.Add(Cue("HimlitRewriteWave", script.Wave.Select(Impact).ToArray()));
        events.Add(Cue("HimlitRewriteComplete"));
        return events;
    }
}
