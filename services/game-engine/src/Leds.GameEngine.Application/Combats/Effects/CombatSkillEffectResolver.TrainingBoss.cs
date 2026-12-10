using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    private static Combatant[] Observed(TacticalCombat battle) => battle.Allies.Concat(battle.Enemies).ToArray();

    private CombatSkillEffectResolution ResolveTrainingBossRotation(
        TacticalCombat battle, Combatant boss, CombatantSkill skill, IReadOnlyCollection<Combatant> targets)
    {
        ConsumeResources(battle, boss, skill);
        var fighters = Observed(battle);
        var events = new List<TacticalCombatEventDto>();
        var log = new List<CombatLogEntryDto>();
        var center = targets.First().Id.Value;
        IReadOnlyList<TacticalImpactDto> first = [];
        for (var hit = 0; hit < 3 && !boss.IsDefeated; hit++)
        {
            var standing = targets.Where(target => !target.IsDefeated).ToArray();
            if (standing.Length == 0) break;
            var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: battle);
            var stepLog = new List<CombatLogEntryDto>();
            ResolveDamage(battle, boss, skill, standing, stepLog, [], allowCounterGuard: false, out _,
                damageMultiplier: .25m, strikeIndex: hit);
            var impacts = TacticalImpactRecorder.Diff(before, fighters, stepLog, battle);
            if (hit == 0) first = impacts;
            else events.Add(TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, skill.Key,
                skill.DisplayName, center, impacts, visual: hit == 2 ? "spin-last" : "spin-hit") with
                {
                    Automatic = true,
                    ThreatenedTargetIds = standing.Select(target => target.Id.Value).ToArray(),
                });
            log.AddRange(stepLog);
        }
        var slowBefore = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: battle);
        var slowed = battle.Allies.Where(unit => !unit.IsDefeated && battle.RankOf(unit) == SideBattleRank.Front).ToArray();
        foreach (var unit in slowed) battle.ApplyTrainingBossSlow(boss, unit);
        if (slowed.Length > 0)
        {
            events.Add(TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, "skill.training.boss.rotation.slow",
                "Ralentissement", slowed[0].Id.Value, TacticalImpactRecorder.Diff(slowBefore, fighters, [], battle), visual: "magic") with { Automatic = true });
            log.Add(CreateLog("EffectApplied", "Rotation mortelle réduit de 15 % la vitesse du rang avant pendant un tour.",
                boss, skill, slowed));
        }
        AppendTrainingBossMotion(battle, boss, battle.AdvanceTrainingBoss, events);
        ResolveTrainingBossPhases(battle, events, log);
        return new(log, PrimaryImpacts: first, FollowUpEvents: events);
    }

    private static void AppendTrainingBossMotion(TacticalCombat battle, Combatant boss,
        Func<TacticalCombat.CounterGuardRankChange?> move, List<TacticalCombatEventDto> events, string? visual = null)
    {
        var before = TacticalImpactRecorder.Capture([boss], includeStateEffects: true, combat: battle);
        if (move() is not { } movement) return;
        events.Add(TacticalCombatEventDto.Move(boss.Id.Value, boss.DisplayName, movement.Rank, movement.Previous)
            with { Impacts = TacticalImpactRecorder.Diff(before, [boss], [], battle), Visual = visual, Automatic = true });
    }

    private void AppendTrainingBossRebound(TacticalCombat battle, Combatant boss,
        List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        AppendTrainingBossMotion(battle, boss, battle.ReboundTrainingBoss, events, "back-jump");
        if (!TacticalCombat.HasTrainingBossTalent(boss, 3)) return;
        var fighters = Observed(battle);
        var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: battle);
        var victims = fighters.Where(unit => !unit.IsDefeated).ToArray();
        foreach (var unit in victims)
        {
            unit.ApplyVitalityDamage(Math.Max(1, (int)Math.Round(unit.MaxVitality * .02, MidpointRounding.AwayFromZero)));
            if (!unit.IsDefeated) continue;
            battle.RegisterCombatantDefeated();
            battle.OnCombatantDefeated(unit.Id.Value);
        }
        events.Add(TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, DeveloperBossTraining.TremorKey,
            "Secousse du retour", boss.Id.Value, TacticalImpactRecorder.Diff(before, fighters, [], battle), visual: "quake") with { Automatic = true, ThreatenedTargetIds = victims.Select(unit => unit.Id.Value).ToArray() });
        log.Add(new(DateTime.UtcNow, "BossTremor", "Secousse du retour : toutes les unités perdent 2 % de leurs PV maximum.",
            boss.Id.Value, DeveloperBossTraining.TremorKey, before.Where(snapshot => snapshot.Vitality > 0).Select(snapshot => snapshot.CombatantId).ToArray()));
    }

    internal void ResolveTrainingBossPhases(TacticalCombat battle, List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        if (battle.TrainingBoss is not { IsDefeated: false } boss || !battle.HasLivingAllies) return;
        TrySummon();
        if (!battle.TryStartTrainingBossMarch()) return;
        var origin = battle.RankOf(boss);
        if (origin != SideBattleRank.Back)
            AppendTrainingBossMotion(battle, boss, () => battle.MoveTrainingBoss(SideBattleRank.Back), events, "back-jump");
        while (battle.RankOf(boss) > SideBattleRank.Front)
        {
            var next = battle.RankOf(boss) - 1;
            AppendTrainingBossMotion(battle, boss, TacticalCombat.HasTrainingBossTalent(boss, 1)
                ? battle.AdvanceTrainingBoss : () => battle.MoveTrainingBoss(next), events);
        }
        if (TacticalCombat.HasTrainingBossTalent(boss, 2))
        {
            var prey = TacticalEnemyAi.ChooseTarget(battle, boss.Id.Value);
            if (prey is null) return;
            var victims = SideBattleTargeting.ResolveTargets(battle, boss, DeveloperBossTraining.Sweep, prey.Id.Value);
            var fighters = Observed(battle);
            var before = TacticalImpactRecorder.Capture(fighters, includeStateEffects: true, combat: battle);
            var sweepLog = new List<CombatLogEntryDto>();
            ResolveDamage(battle, boss, DeveloperBossTraining.Sweep, victims, sweepLog, [], allowCounterGuard: false, out _);
            events.Add(TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, DeveloperBossTraining.Sweep.Key,
                "Balayage de bois · Dernière marche", prey.Id.Value,
                TacticalImpactRecorder.Diff(before, fighters, sweepLog, battle), visual: "hammer") with { Automatic = true, ThreatenedTargetIds = victims.Select(target => target.Id.Value).ToArray() });
            log.AddRange(sweepLog);
            if (!boss.IsDefeated) AppendTrainingBossRebound(battle, boss, events, log);
        }
        else
            AppendTrainingBossMotion(battle, boss, () => battle.MoveTrainingBoss(SideBattleRank.Back), events, "back-jump");
        if (!boss.IsDefeated && battle.HasLivingAllies) TrySummon();

        void TrySummon()
        {
            if (!battle.TrainingBossCanSummon) return;
            var summon = DeveloperBossTraining.CreateCompanion("· Renfort");
            if (!battle.TryAddTrainingBossReinforcement(summon)) return;
            events.Add(TacticalCombatEventDto.Skill(boss.Id.Value, boss.DisplayName, DeveloperBossTraining.SummonKey,
                "Appel du renfort", summon.Id.Value, [], visual: "summon") with { SpawnedId = summon.Id.Value, Automatic = true });
            log.Add(new(DateTime.UtcNow, "BossReinforcement", "Un mannequin de renfort entre au premier rang.",
                boss.Id.Value, DeveloperBossTraining.SummonKey, [summon.Id.Value]));
        }
    }
}
