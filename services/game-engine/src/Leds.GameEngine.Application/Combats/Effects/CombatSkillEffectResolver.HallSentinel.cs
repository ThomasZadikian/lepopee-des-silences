using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static void ResolveSentinelPreparation(TacticalCombat battle, Combatant actor, CombatantSkill skill,
        IReadOnlyCollection<Combatant> targets, List<CombatLogEntryDto> log)
    {
        var target = targets.Single();
        var preview = battle.PrepareSentinelSeal(actor, battle.RankOf(target), skill.Key == TacticalCombat.SentinelGateKey);
        var ranks = string.Join(" et ", preview.Ranks.Select(TacticalCombat.SentinelRankName));
        var safe = preview.SafeRank is { } rank ? $" Rang sûr : {TacticalCombat.SentinelRankName(rank)}." : "";
        log.Add(CreateLog("SentinelSealPrepared",
            $"« {skill.DisplayName} » menace {ranks} à la prochaine activation de la Sentinelle.{safe}",
            actor, skill, [target]));
    }

    public void ResolveSentinelPendingSeal(TacticalCombat battle, Combatant actor,
        List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        if (!TacticalCombat.IsHallSentinel(actor) || actor.IsDefeated
            || battle.ActiveCombatantId != actor.Id.Value) return;

        var observed = battle.Allies.Concat(battle.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: battle);
        if (battle.TakeSentinelSeal(actor) is not { } seal) return;

        var key = seal.IsGate ? TacticalCombat.SentinelGateImpactKey : TacticalCombat.SentinelSealImpactKey;
        var name = seal.IsGate ? "Dernière Porte : impact" : "Sceau du Seuil : impact";
        var verdict = !seal.IsGate && TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelVerdict, 1);
        var power = seal.IsGate || verdict ? 15 : 12;
        var targets = battle.Allies.Where(unit => !unit.IsDefeated && seal.Ranks.Contains(battle.RankOf(unit)))
            .OrderBy(unit => battle.RankOf(unit)).ThenBy(unit => battle.PositionOf(unit.Id.Value).Slot).ToArray();
        var skill = CombatantSkill.Create(key, name, "Damage", "AllEnemies", "Damage", 0, 0, power,
            tags: ["area"], category: "Magic", tacticalRange: 4, tacticalAreaShape: TacticalAreaShape.Cross,
            emotionalRegister: "Effroi");
        var actionLog = new List<CombatLogEntryDto>();
        var redirects = new List<AllyRedirectDto>();
        var impacted = false;
        foreach (var target in targets)
        {
            var multiplier = !seal.IsGate && seal.Weakened ? .50m : 1m;
            if (verdict && targets.Length == 1 && TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelVerdict, 2))
                multiplier *= 1.15m;
            if (verdict && TacticalCombat.SentinelLintelTarget(actor) == target.Id.Value)
                multiplier *= 1.20m;

            var avatarGuard = target.Guard;
            var avatarVitality = target.CurrentVitality;
            var hit = ResolveDamage(battle, actor, skill, [target], actionLog, redirects,
                allowCounterGuard: false, out _, damageMultiplier: multiplier);
            if (!hit.Contains(target.Id.Value) || avatarGuard == target.Guard && avatarVitality == target.CurrentVitality)
                continue;
            impacted = true;
            if (!seal.IsGate) battle.ConsumeSentinelLintelTarget(actor, target);
        }

        if (!impacted && !seal.IsGate)
        {
            battle.ResolveSentinelEmptySeal(actor);
            actionLog.Add(CreateLog("SentinelSealEvaded", "Aucun héros n’est touché par le Sceau du Seuil.",
                actor, skill, targets));
        }
        else if (targets.Length == 0)
            actionLog.Add(CreateLog("SentinelSealEvaded", "Aucun héros n’occupe les rangs de la Dernière Porte.",
                actor, skill, targets));

        events.Add(TacticalCombatEventDto.Skill(actor.Id.Value, actor.DisplayName, skill.Key, skill.DisplayName,
            targets.Length > 0 ? targets[0].Id.Value : actor.Id.Value,
            TacticalImpactRecorder.Diff(before, observed, actionLog, battle), allyRedirects: redirects.Count > 0 ? redirects : null)
            with
            {
                Automatic = true,
                GroundRanks = seal.Ranks.Select(SideBattleRanks.WireName).ToArray(),
                ThreatenedTargetIds = targets.Length > 0 ? targets.Select(target => target.Id.Value).ToArray() : null,
            });
        log.AddRange(actionLog);
    }

    private static void ApplySentinelPreImpact(TacticalCombat battle, Combatant actor, Combatant target,
        CombatantSkill skill, List<CombatLogEntryDto> log)
    {
        if (skill.Key != TacticalCombat.SentinelSealImpactKey || target.Guard == 0
            || !TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelSommation, 3)) return;

        var drained = Math.Min(4, target.Guard);
        target.ApplyDamage(drained);
        log.Add(CreateLog("DamageApplied", $"Le Sceau retire {drained} garde à {target.DisplayName}.", actor, skill, [target]));
    }

    private static void ObserveSentinelHit(TacticalCombat battle, Combatant actor, Combatant target,
        CombatantSkill skill, int previousGuard, int vitalityDamage, List<CombatLogEntryDto> log)
    {
        battle.RecordSentinelDamage(actor, vitalityDamage);
        if (battle.NotifySentinelGuardBreak(actor, target, previousGuard))
            log.Add(CreateLog("StatusApplied", "La garde de la Sentinelle cède : le Sceau est affaibli et Assise de pierre est disponible.",
                target, skill, [target]));

        if (!TacticalCombat.IsHallSentinel(actor) || target.IsDefeated) return;
        if (skill.Key == TacticalCombat.SentinelLintelKey)
            battle.RecordSentinelLintelTarget(actor, target);
        if (skill.Key == TacticalCombat.SentinelWaveKey)
            battle.ApplySentinelSlow(actor, target, 15);
        if (skill.Key == TacticalCombat.SentinelSealImpactKey && TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelSommation, 1))
        {
            battle.ApplySentinelSlow(actor, target, 10);
            if (TacticalCombat.HasSentinelTalent(actor, TacticalCombat.SentinelSommation, 5))
                battle.ApplySentinelPressure(target);
        }
    }
}
