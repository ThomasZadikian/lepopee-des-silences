using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ResolveButlerBow(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        List<CombatLogEntryDto> log)
    {
        var allies = battle.Enemies.Where(unit => !unit.IsDefeated).ToArray();
        foreach (var ally in allies)
        {
            if (!battle.HealingBlocked) ResolveHeal(battle,actor,skill,[ally],log,TacticalCombat.WatcherPercent(ally.MaxVitality,5),criticalFixedHeal:true,applyThirdCup:false);
            battle.InspireButlerCamp(ally, actor);
        }
        log.Add(CreateLog("StatusApplied", "Révérence : +15 % de dégâts infligés pendant 3 tours.", actor, skill, allies));
    }

    private static void ResolveButlerTea(TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant target,
        List<CombatLogEntryDto> log)
    {
        if (!battle.HealingBlocked) ResolveHeal(battle,actor,skill,[target],log,TacticalCombat.WatcherPercent(target.MaxVitality,25),criticalFixedHeal:true,applyThirdCup:false);
        battle.ApplyButlerTeaBuff(target, actor);
        log.Add(CreateLog("StatusApplied", "Thé fortifiant : +10 % d’attaque pendant 3 tours.", actor, skill, [target]));
    }

    private static void ResolveButlerCall(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        List<CombatLogEntryDto> log, List<TacticalCombatEventDto> events)
    {
        var level = Math.Max(1, actor.EnemyTalents!.Progression.Level - 1);
        var count = Math.Min(2, battle.OpenEnemySlots);
        var rankBefore = battle.RankOf(actor);
        for (var i = 0; i < count; i++)
        {
            var branch = ((battle.CurrentTick + i) % 3) switch
            {
                0 => "service", 1 => "casse", _ => "interrompu",
            };
            var escort = DeveloperPlateauTraining.Create(level, branch, "Common", roomStatBonusPercent: battle.ButlerRoomStatBonus);
            if (!battle.TryAddButlerEscort(actor, escort)) break;
            events.Add(TacticalCombatEventDto.Skill(actor.Id.Value, actor.DisplayName, skill.Key,
                skill.DisplayName, escort.Id.Value, [], visual: "summon")
                with { SpawnedId = escort.Id.Value, Automatic = true });
            log.Add(CreateLog("ButlerReinforcement", "Le Majordome appelle un Porteur de Plateau.", actor, skill, [escort]));
        }
        if (rankBefore != battle.RankOf(actor))
            events.Add(TacticalCombatEventDto.Move(actor.Id.Value, actor.DisplayName, battle.RankOf(actor), rankBefore)
                with { Automatic = true });
    }
}
