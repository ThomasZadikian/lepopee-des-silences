using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ResolveWatcherUtility(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log,
        List<TacticalCombatEventDto> events)
    {
        if (!TacticalCombat.IsHallWatcher(actor))
            throw new DomainException("Cette technique est réservée au Veilleur.");
        var target = targets.Single();
        switch (skill.Key)
        {
            case TacticalCombat.WatcherWard:
                if (target == actor || target.Side != actor.Side || target.IsDefeated)
                    throw new DomainException("Regard protecteur requiert un autre allié vivant.");
                foreach (var ally in battle.Enemies)
                {
                    if (ally == target) continue;
                    if (battle.RemoveWatcherStatus(ally, TacticalCombat.WatcherProtected))
                        battle.RemoveWatcherStatus(ally, TacticalCombat.WatcherMirror);
                }
                battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherProtected, "Regard protecteur", 25, 3);
                if (TacticalCombat.WatcherTalent(actor, "Vigie", 1) && !battle.HealingBlocked)
                    ResolveHeal(battle,actor,skill,[target],log,TacticalCombat.WatcherPercent(target.MaxVitality,5),criticalFixedHeal:true,applyThirdCup:false);
                if (TacticalCombat.WatcherTalent(actor, "Clairvoyance", 1))
                    battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherMirror, "Bouclier réflecteur", 5, 3);
                log.Add(CreateLog("StatusApplied", $"Le Veilleur protège {target.DisplayName} pendant 3 tours.", actor, skill, [target]));
                break;
            case TacticalCombat.WatcherVigil:
                battle.ApplyWatcherStatus(actor, actor, TacticalCombat.WatcherSacrifice, "Veille éternelle", 50, 2);
                log.Add(CreateLog("StatusApplied", "Le Veilleur s’expose : +50 % de dégâts subis pendant 2 tours.", actor, skill, [actor]));
                break;
            case TacticalCombat.WatcherSight:
                battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherMarkedBySight, "Regard clairvoyant", 4, 3);
                battle.ApplyWatcherStatus(target, actor, "hall.watcher.sight-slow", "Ralentissement du Veilleur", -10, 3,
                    stat: CombatStat.Speed, asPercent: true, action: skill.DisplayName);
                if (TacticalCombat.WatcherTalent(actor, "Clairvoyance", 4) && battle.WatcherPull(target) is { } change)
                    events.Add(TacticalCombatEventDto.Move(target.Id.Value, target.DisplayName, change.Rank, change.Previous)
                        with { Automatic = true, WatcherPullSourceId = actor.Id.Value });
                log.Add(CreateLog("StatusApplied", $"{target.DisplayName} est dévoilé : +4 % de dégâts subis, −10 % de vitesse.", actor, skill, [target]));
                break;
        }
    }

    private static void ApplyWatcherAttack(TacticalCombat battle, Combatant actor, Combatant target,
        CombatantSkill skill, int vitalityDamage, int guard, List<CombatLogEntryDto> log)
    {
        if (!TacticalCombat.IsHallWatcher(actor) || actor.IsDefeated) return;
        if (skill.Key == TacticalCombat.WatcherLantern && vitalityDamage > 0 && !target.IsDefeated)
        {
            var burn = Math.Max(1, TacticalCombat.WatcherPercent(vitalityDamage, 10));
            battle.ApplyWatcherStatus(target, actor, "hall.watcher.blue-fire", "Flamme bleue", burn, 5,
                add: true, periodic: true, action: skill.DisplayName);
            log.Add(CreateLog("StatusApplied", $"{target.DisplayName} brûle : {burn} PV par tour pendant 5 tours.", actor, skill, [target]));
        }
        if (skill.Key != TacticalCombat.WatcherInquisition || vitalityDamage + guard <= 0) return;

        if (target.IsDefeated)
        {
            if (TacticalCombat.WatcherTalent(actor, "Inquisition", 5)
                && TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherSentence) is not null)
                battle.ApplyWatcherStatus(actor, actor, TacticalCombat.WatcherTransfer, "Sentence à transmettre", 1);
            return;
        }
        battle.ApplyWatcherStatus(actor, target, TacticalCombat.WatcherFocus, "Cible de l’Inquisition", 1);
        if (!TacticalCombat.WatcherTalent(actor, "Inquisition", 2)) return;
        if (battle.RemoveWatcherStatus(actor, TacticalCombat.WatcherTransfer))
            battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherSentence, "Inquisition éternelle", 5, add: true);
        battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherMark, "Inquisition", 3, 3, add: true);
        if (TacticalCombat.WatcherTalent(actor, "Inquisition", 3)
            && TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherMark)?.Magnitude >= 9)
        {
            battle.RemoveWatcherStatus(target, TacticalCombat.WatcherMark);
            battle.ApplyWatcherStatus(target, actor, TacticalCombat.WatcherSentence, "Inquisition éternelle", 5, add: true);
            log.Add(CreateLog("StatusApplied", $"{target.DisplayName} subit Inquisition éternelle : +5 % de dégâts subis jusqu’à la fin du combat.", actor, skill, [target]));
        }
        else
            log.Add(CreateLog("StatusApplied", $"L’Inquisition de {target.DisplayName} est renouvelée pour 3 tours.", actor, skill, [target]));
    }

    internal const string HallSconcesExtinguishedLog = "HallSconcesExtinguished";

    private static Guid? HallSconcesExtinguishedBy(IEnumerable<CombatLogEntryDto> actionLog) =>
        actionLog.FirstOrDefault(entry => entry.Type == HallSconcesExtinguishedLog)?.ActorId;

    private static void WatcherObserveDamage(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill,
        int hp, int guard, List<CombatLogEntryDto> log)
    {
        if (hp + guard <= 0) return;
        battle.RecordWatcherThreat(actor, hp);
        if (battle.WatcherObserveAllyDamage(target))
            log.Add(CreateLog(HallSconcesExtinguishedLog, "Le Veilleur éteint les bougies du Hall : −10 % de précision pour les deux camps.", target, skill, []));
    }

    private static void WatcherReflect(TacticalCombat battle, Combatant attacker, Combatant target, CombatantSkill skill,
        int hp, int guard, List<CombatLogEntryDto> log)
    {
        if (attacker.IsDefeated || attacker.Side == target.Side || hp + guard <= 0
            || TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherMirror)?.FirstStackSourceId is not { } id
            || battle.Enemies.FirstOrDefault(e => e.Id.Value == id && !e.IsDefeated) is not { } watcher)
            return;
        battle.RemoveWatcherStatus(target, TacticalCombat.WatcherMirror);
        var percent = TacticalCombat.WatcherTalent(watcher, "Clairvoyance", 5)
            && TacticalCombat.WatcherStatus(attacker, TacticalCombat.WatcherMarkedBySight)?.FirstStackSourceId == id ? 15 : 5;
        var amount = TacticalCombat.WatcherPercent(hp + guard, percent);
        if (amount > 0)
        {
            var before = attacker.CurrentVitality + attacker.Guard;
            attacker.ApplyDamage(amount);
            var returned = attacker.CurrentVitality + attacker.Guard < before;
            log.Add(CreateLog("WatcherReflection", $"Le bouclier réflecteur renvoie {amount} dégâts à {attacker.DisplayName}.", watcher, skill, [attacker]) with
            {
                Reflection = returned ? new("watcher", target.Id.Value, attacker.Id.Value, Returned: true) : null,
            });
            if (attacker.IsDefeated)
            {
                battle.RegisterCombatantDefeated();
                battle.OnCombatantDefeated(attacker.Id.Value);
            }
        }
        if (!battle.HealingBlocked && TacticalCombat.WatcherTalent(watcher, "Clairvoyance", 2))
            foreach (var ally in battle.Enemies.Where(e => !e.IsDefeated))
                ally.ApplyHeal(TacticalCombat.WatcherPercent(ally.MaxVitality, 1));
    }
}
