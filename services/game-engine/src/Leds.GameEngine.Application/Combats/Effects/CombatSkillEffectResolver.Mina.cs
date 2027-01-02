using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ResolveMinaUtility(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log, bool goldProtectsAtCast)
    {
        if (!MinaCombatKit.HasStandProud(actor)) return;
        switch (skill.Key)
        {
            case MinaCombatKit.Miniature:
                foreach (var target in targets.Where(target => target.Side != actor.Side))
                    MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.MiniatureMark, MinaCombatKit.SentinelEchoName);
                break;
            case MinaCombatKit.TheWorld:
                MinaCombatKit.ApplyStatus(battle, actor, actor, MinaCombatKit.WorldStop, "Temps dérobé : portée", turns: 1,
                    action: skill.DisplayName);
                foreach (var enemy in battle.Enemies.Where(enemy => !enemy.IsDefeated))
                    MinaCombatKit.ApplyStatus(battle, enemy, actor, MinaCombatKit.WorldStop, "Temps figé", turns: 1,
                        kind: StatusEffectKind.Stun, action: skill.DisplayName);
                break;
            case MinaCombatKit.GoldExperience:
                if (goldProtectsAtCast)
                    MinaCombatKit.ApplyStatus(battle, actor, actor, MinaCombatKit.GoldGuard, "Sillage d’or : protection",
                        action: skill.DisplayName);
                else
                    foreach (var target in targets)
                    {
                        var friendly = target.Side == actor.Side;
                        if (friendly && battle.HealingBlocked) continue;
                        MinaCombatKit.ApplyStatus(battle, target, actor,
                            friendly ? MinaCombatKit.GoldHeal : MinaCombatKit.GoldDamage, skill.DisplayName,
                            friendly ? 5 : 2, kind: friendly ? StatusEffectKind.HealOverTime : StatusEffectKind.DamageOverTime,
                            isMaxVitalityPercent: true, tickEveryTurns: 1, addMagnitude: true, action: skill.DisplayName);
                    }
                break;
        }
        log.Add(CreateLog("EffectApplied", $"{actor.DisplayName} lance « {skill.DisplayName} ».", actor, skill,
            goldProtectsAtCast ? [actor] : targets));
    }

    private static bool BelowVitalityRatio(Combatant actor, int percent) =>
        (long)actor.CurrentVitality * 100 < (long)actor.MaxVitality * percent;

    private static void FinishMinaHealing(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets)
    {
        if (skill.Key != MinaCombatKit.StandProud || !MinaCombatKit.Talent(actor, "crazy-diamond", 2)) return;
        foreach (var target in targets.Where(t => t.Side == actor.Side && !t.IsDefeated))
        {
            var magical = TacticalBasicAttack.UsesMagic(target);
            var stat = magical ? CombatStat.MagicAttack : CombatStat.AttackPower;
            if (!BelowVitalityRatio(actor, 35))
            {
                if (MinaCombatKit.Talent(actor, "crazy-diamond", 3))
                    MinaCombatKit.ApplyStatus(battle, target, actor, "mina.diamond.power", magical ? "Attaque magique augmentée" : "Attaque augmentée", 5, 2,
                        stat: stat, isStatPercent: true, action: skill.DisplayName);
                continue;
            }

            var roll = DeterministicCombatRoll.UnitInterval(BuildHitSeed(battle, actor, target, skill) + ":diamond-side-effect");
            if (roll < 1 / 3d)
                MinaCombatKit.ApplyStatus(battle, target, actor, "mina.diamond.penalty", magical ? "Attaque magique réduite" : "Attaque réduite", -10, 2,
                    stat: stat, isStatPercent: true, action: skill.DisplayName);
            else if (roll < 2 / 3d)
                MinaCombatKit.ApplyStatus(battle, target, actor, "mina.diamond.pain", "Contrecoup", 1, 5,
                    kind: StatusEffectKind.DamageOverTime, isMaxVitalityPercent: true, tickEveryTurns: 1, action: skill.DisplayName);
            else
                MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.DiamondDrift, "Déplacement imminent", roll < 5 / 6d ? -1 : 1,
                    1, action: skill.DisplayName);
        }
    }

    internal const string MinaMiniatureExplosionLog = "MinaMiniatureExplosion";

    private static Combatant? TriggerMinaMiniature(TacticalCombat battle, Combatant attacker, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log)
    {
        var mark = MinaCombatKit.Find(attacker, MinaCombatKit.MiniatureMark);
        if (mark?.FirstStackSourceId is not { } casterId
            || targets.FirstOrDefault(unit => unit.Id.Value == casterId && unit.Side != attacker.Side && !unit.IsDefeated) is not { } mina)
            return null;

        MinaCombatKit.Consume(attacker, MinaCombatKit.MiniatureMark);
        var dealt = ApplyMinaReactionDamage(battle, mina, attacker, TacticalBasicAttack.DamageAgainst(mina, attacker,battle.UsesCampaignBalance));
        if (!attacker.IsDefeated && dealt > 0 && MinaCombatKit.Talent(mina, "killer-queen", 5))
            MinaCombatKit.ApplyStatus(battle, attacker, mina, MinaCombatKit.MiniatureTrace, "Trace de l’Écho sentinelle",
                MinaCombatKit.Percent(dealt, 25), kind: StatusEffectKind.DamageOverTime,
                tickEveryTurns: 3, addMagnitude: true, action: MinaCombatKit.SentinelEchoName);
        log.Add(CreateLog(MinaMiniatureExplosionLog, $"L’Écho sentinelle explose et inflige {dealt} dégâts à {attacker.DisplayName}.",
            mina, skill, [attacker]));
        return mina;
    }

    private static void AccrueMinaSlowAttempt(TacticalCombat battle, Combatant attacker, IReadOnlyCollection<Combatant> targets)
    {
        var slow = MinaCombatKit.Find(attacker, MinaCombatKit.WorldSlow);
        if (slow?.FirstStackSourceId is not { } ownerId || targets.FirstOrDefault(
            unit => unit.Id.Value == ownerId && unit.Side != attacker.Side && !unit.IsDefeated) is not { } mina
            || !MinaCombatKit.Talent(mina, "the-world", 3))
            return;

        // Extra slow remains bound to the exact expiration of the original Rémanence slow.
        battle.StackMinaSlow(attacker, slow, mina);
    }

    private static void ObserveMinaImpact(TacticalCombat battle, Combatant actor, Combatant target, CombatantSkill skill,
        int actualDamage, List<TacticalCombatEventDto>? events)
    {
        if (actualDamage <= 0 || target.IsDefeated) return;

        battle.TryApplyMinaWorldExposure(target);

        if (skill.Key == MinaCombatKit.StandProud && MinaCombatKit.HasStandProud(actor))
        {
            if (MinaCombatKit.Talent(actor, "killer-queen", 1))
            {
                var old = MinaCombatKit.Find(target, MinaCombatKit.PrimaryBomb);
                if (old is null)
                    MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.PrimaryBomb, "Bombe d’écho",
                        MinaCombatKit.Percent(actualDamage, 50), 3, StatusEffectKind.DamageOverTime, tickEveryTurns: 3,
                        action: skill.DisplayName);
                else if (MinaCombatKit.Talent(actor, "killer-queen", 3))
                    battle.StackMinaPrimaryBomb(target, old, actor);
            }
            if (MinaCombatKit.Talent(actor, "the-world", 2))
            {
                MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.WorldSlow, "Temps dérobé : ralentissement",
                    -25, 2, stat: CombatStat.Speed, isStatPercent: true, action: skill.DisplayName);
                MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.WorldWeakness, "Temps dérobé : dégâts subis",
                    10, 2, action: skill.DisplayName);
            }
        }
        if (skill.Key == MinaCombatKit.Restoration && MinaCombatKit.Talent(actor, "crazy-diamond", 4))
        {
            MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.DiamondImmobile, "Immobilisé", -100, 3,
                stat: CombatStat.Movement, isStatPercent: true, action: skill.DisplayName);
            MinaCombatKit.ApplyStatus(battle, target, actor, MinaCombatKit.DiamondExposure, "Recomposition : dégâts subis",
                15, 3, action: skill.DisplayName);
            if (MinaCombatKit.Talent(actor, "crazy-diamond", 5) && battle.PullMinaRestorationTarget(target) is { } change)
                events?.Add(TacticalCombatEventDto.Move(target.Id.Value, target.DisplayName, change.Rank, change.Previous)
                    with { Automatic = true });
        }
    }

    private static int ApplyMinaReactionDamage(TacticalCombat battle, Combatant source, Combatant target, int amount)
    {
        var before = target.CurrentVitality + target.Guard;
        if (amount <= 0 || target.IsDefeated) return 0;
        target.ApplyDamage(amount);
        target.RecordLastAttacker(source.Id.Value);
        target.RecordDamageTaken(amount);
        if (target.IsDefeated)
        {
            battle.RegisterCombatantDefeated();
            battle.OnCombatantDefeated(target.Id.Value);
        }
        return before - (target.CurrentVitality + target.Guard);
    }
}
