using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats.Tactical;
using TacticalFight = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>Records committed impact amounts once, before persisting a command or a new encounter.</summary>
public static class CombatDamageRecorder
{
    public static void Record(TacticalFight combat, IReadOnlyList<TacticalCombatEventDto> events)
    {
        if (events.Count == 0) return;
        var roster = combat.Allies.Concat(combat.Enemies).ToDictionary(unit => unit.Id.Value);

        foreach (var action in events)
        foreach (var impact in action.Impacts)
        {
            if (impact.VitalityCapacityOnly) continue;
            var damage = Math.Max(0, impact.VitalityDelta);
            var guard = Math.Max(0, impact.GuardAbsorbed);
            var landed = damage > 0 || guard > 0;
            var immune = impact.Effectiveness == "Immune";
            if (!landed && !impact.Missed && !impact.Dodged && !immune) continue;

            var periodic = impact.PeriodicEffect is not null;
            var sources = impact.PeriodicEffect?.SourceIds.Distinct().Take(2).ToArray();
            Guid? sourceId = periodic ? sources is [var single] ? single : null : action.ActorId;
            var skillKey = periodic ? null : action.SkillKey;
            var skillName = impact.PeriodicEffect?.Name ?? action.SkillName ?? "Effet de combat";
            var target = roster.GetValueOrDefault(impact.CombatantId);
            var source = sourceId.HasValue ? roster.GetValueOrDefault(sourceId.Value) : null;

            // Some reactions bleed back into the initiating action's impact list.
            // Credit a unique engine-confirmed reaction, never the apparent caster of
            // a blow dealt to itself or an unknown share of a pooled status.
            if (!periodic && source?.Side == target?.Side && impact.DamageCredit is { } credit)
            {
                source = roster.GetValueOrDefault(credit.SourceId);
                skillName = credit.SkillName;
                skillKey = credit.SkillKey;
            }
            if (source is null || target is null || source.Side == target.Side)
                source = null;

            var critical = landed && !periodic && impact.Critical;
            combat.DamageMeter.Add(new(
                SourceId: source?.Id.Value,
                SourceName: source?.DisplayName ?? "Sans attribution",
                Side: source?.Side.ToString() ?? "Unattributed",
                SkillKey: skillKey,
                SkillName: skillName,
                Normal: !periodic && !critical ? damage : 0,
                Critical: critical ? damage : 0,
                Periodic: periodic ? damage : 0,
                Guard: guard,
                Hits: landed && !periodic ? 1 : 0,
                CriticalHits: critical ? 1 : 0,
                PeriodicHits: landed && periodic ? 1 : 0,
                PeriodicCriticalHits: landed && periodic && impact.Critical ? 1 : 0,
                Misses: !landed && impact.Missed && !impact.Dodged && !immune ? 1 : 0,
                Dodges: !landed && impact.Dodged && !immune ? 1 : 0,
                Immunities: !landed && immune ? 1 : 0));
        }
    }
}
