using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ResolvePlateauUtility(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        List<CombatLogEntryDto> log, List<TacticalCombatEventDto> events)
    {
        if (!TacticalCombat.IsHallPlateau(actor))
            throw new DomainException("Cette technique est réservée au Porteur de Plateau.");

        var destination = battle.RankOf(actor) is SideBattleRank.Back ? SideBattleRank.Middle : SideBattleRank.Back;
        AppendPlateauMove(actor, battle.PlateauStepTo(actor, destination), events);
        log.Add(CreateLog("SkillUsed", $"{actor.DisplayName} change de rang avec Pas glissé.", actor, skill, [actor]));
    }

    private static decimal PlateauDamageMultiplier(
        TacticalCombat? battle, Combatant actor, Combatant target, CombatantSkill skill, bool secondary)
    {
        if (battle is null || !TacticalCombat.IsHallPlateau(actor)) return 1m;
        if (skill.Key == TacticalCombat.PlateauGrandService) return secondary ? .55m : 1m;
        if (skill.Key != TacticalCombat.PlateauService) return 1m;
        var multiplier = TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauMobilityBranch, 5)
            && TacticalCombat.HasPlateauAngle(actor)
            && battle.RankOf(target) is SideBattleRank.Middle or SideBattleRank.Back ? 1.20m : 1m;
        if (TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 3)
            && TacticalCombat.IsPlateauExposed(target)) multiplier *= 1.15m;
        return multiplier;
    }

    private static void ApplyPlateauGuardChip(
        TacticalCombat? battle, Combatant actor, Combatant target, CombatantSkill skill)
    {
        if (battle is null || !TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 1)) return;
        var chip = skill.Key switch
        {
            TacticalCombat.PlateauService => 5,
            TacticalCombat.PlateauRevers when TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 4) => 6,
            _ => 0
        };
        var amount = Math.Min(target.Guard, chip);
        if (amount > 0) target.ApplyDamage(amount);
    }

    private static void ApplyPlateauHit(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill,
        int guardBefore, int absorbed, int vitalityDamage, List<TacticalCombatEventDto>? events, List<CombatLogEntryDto> log)
    {
        if (target.IsDefeated || absorbed + vitalityDamage <= 0 || guardBefore <= 0 || target.Guard != 0
            || !TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 2)
            || skill.Key is not (TacticalCombat.PlateauService or TacticalCombat.PlateauRevers)) return;
        battle.ApplyPlateauExposure(target, actor, skill.DisplayName);
        log.Add(CreateLog("StatusApplied", $"{target.DisplayName} est Exposé : +10 % de dégâts physiques subis.", actor, skill, [target]));
        if (skill.Key == TacticalCombat.PlateauRevers && TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauBreakerBranch, 5))
            AppendPlateauMove(target, battle.PlateauReversPush(target), events);
    }

    private static void FinishPlateauDamage(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Guid> hitTargetIds, List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        if (!TacticalCombat.IsHallPlateau(actor)) return;
        if (skill.Key is not (TacticalCombat.PlateauService or TacticalCombat.PlateauRenverse)) return;

        if (skill.Key == TacticalCombat.PlateauService)
            TacticalCombat.ConsumePlateauAngle(actor); // also spent when a cast misses or targets the front

        var immunized = log.Where(entry => entry.ActorId == actor.Id.Value && entry.SkillKey == skill.Key && entry.Type == "ImmuneHit")
            .SelectMany(entry => entry.TargetIds).ToHashSet();
        var affected = hitTargetIds.Where(id => !immunized.Contains(id)).ToHashSet();
        if (affected.Count == 0) return;

        if (skill.Key == TacticalCombat.PlateauService)
            AppendPlateauMove(actor, battle.PlateauMoveAfterService(actor), events);

        if (!TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauDelayBranch, 1)) return;
        var targets = battle.Allies.Concat(battle.Enemies).Where(target => !target.IsDefeated && affected.Contains(target.Id.Value)).ToArray();
        if (skill.Key == TacticalCombat.PlateauService && !actor.IsDefeated
            && TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauDelayBranch, 3)
            && targets.Any(TacticalCombat.HasPlateauDelay))
        {
            actor.GainMana(4);
            log.Add(CreateLog("ManaRestored", $"{actor.DisplayName} récupère jusqu’à 4 mana grâce à Économie de geste.",
                actor, skill, [actor]));
        }
        var slow = skill.Key == TacticalCombat.PlateauRenverse && affected.Count >= 2
            && TacticalCombat.PlateauTalent(actor, TacticalCombat.PlateauDelayBranch, 5) ? 15 : 10;
        foreach (var target in targets)
        {
            battle.ApplyPlateauDelay(target, actor, slow, skill.DisplayName);
            log.Add(CreateLog("StatusApplied", $"{target.DisplayName} subit Retard de service.", actor, skill, [target]));
        }
    }

    private static void AppendPlateauMove(Combatant actor, TacticalCombat.CounterGuardRankChange? change,
        List<TacticalCombatEventDto>? events)
    {
        if (change is null || events is null) return;
        events.Add(TacticalCombatEventDto.Move(actor.Id.Value, actor.DisplayName, change.Rank, change.Previous)
            with { Automatic = true });
    }
}
