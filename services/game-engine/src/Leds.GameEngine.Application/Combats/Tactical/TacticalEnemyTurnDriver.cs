using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.SharedBuildingBlocks.Time;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Application.Combats.Typing;

namespace Leds.GameEngine.Application.Combats.Tactical;

/// <summary>Ce qu'un enchaînement de tours ennemis a produit.</summary>
public sealed record TacticalEnemyTurnsResult(
    IReadOnlyList<CombatLogEntryDto> LogEntries,
    IReadOnlyList<TacticalCombatEventDto> Events);

public interface ITacticalEnemyTurnDriver
{
    /// <summary>
    /// Joue les tours ennemis tant que la main leur appartient, et s'arrête dès qu'un allié la
    /// reprend ou que le combat s'achève.
    /// </summary>
    TacticalEnemyTurnsResult PlayWhileEnemyHasInitiative(Domain.Combats.Tactical.TacticalCombat combat);
}

/// <summary>
/// Fait agir les ennemis.
/// </summary>
/// <remarks>
/// <para>
/// Extrait de la commande de fin de tour parce qu'il faut le même enchaînement à <b>deux</b>
/// moments : quand le joueur passe la main, et dès l'ouverture du combat si l'initiative revient
/// à l'adversaire. Sans le second, un combat où la créature la plus rapide ouvre restait bloqué
/// pour toujours — le joueur n'a pas la main, et rien ne la lui rend.
/// </para>
/// </remarks>
public sealed partial class TacticalEnemyTurnDriver : ITacticalEnemyTurnDriver
{
    private sealed record EnemySkillPlan(
        CombatantSkill Skill,
        Guid TargetId,
        IReadOnlyCollection<Combatant> Targets);

    /// <summary>
    /// Plafond de sécurité sur les tours enchaînés. Un combat réel n'en produit qu'une poignée ;
    /// ce garde-fou n'existe que pour qu'un état incohérent échoue franchement au lieu de
    /// boucler indéfiniment dans une requête HTTP.
    /// </summary>
    private const int MaxChainedEnemyTurns = 64;

    /// <summary>Seuil de PV pour déclencher un soin (50%).</summary>
    private const double HealThreshold = 0.5;

    // Optional authored skill preferences; target legality and resources still belong to BuildPlan.
    internal const string PreferUnmarkedTargets = "ai:prefer-unmarked";
    internal const string PreferCoverage = "ai:prefer-coverage";

    private readonly ICombatSkillEffectResolver _effectResolver;
    private readonly IClock _clock;
    private readonly IReadOnlyCollection<IBossBehavior> _bossBehaviors;
    private readonly Func<Domain.Combats.Tactical.TacticalCombat, Combatant, SideBattleRank?>? _scriptedMove;

    public TacticalEnemyTurnDriver(
        ICombatSkillEffectResolver effectResolver,
        IClock clock,
        IEnumerable<IBossBehavior> bossBehaviors,
        Func<Domain.Combats.Tactical.TacticalCombat, Combatant, SideBattleRank?>? scriptedMove = null)
    {
        _effectResolver = effectResolver;
        _clock = clock;
        _bossBehaviors = bossBehaviors.ToArray();
        _scriptedMove = scriptedMove;
    }

    public TacticalEnemyTurnsResult PlayWhileEnemyHasInitiative(
        Domain.Combats.Tactical.TacticalCombat combat)
    {
        ArgumentNullException.ThrowIfNull(combat);

        var log = new List<CombatLogEntryDto>();
        var events = new List<TacticalCombatEventDto>();
        var guard = 0;

        if(_effectResolver is CombatSkillEffectResolver iceEffects){iceEffects.ResolveMinaGolemAutomatic(combat,events,log);iceEffects.ResolveMinaDarkAutomatic(combat,events,log);iceEffects.ResolveIceAutomatic(combat,events,log);}
        while (combat.Status == CombatStatus.Active && IsEnemyTurn(combat))
        {
            if (++guard > MaxChainedEnemyTurns)
                throw new InvalidOperationException(
                    "Tactical enemy turns did not settle; aborting to avoid an endless loop.");

            var actor = combat.Enemies.First(enemy => enemy.Id.Value == combat.ActiveCombatantId);
            if (!actor.IsDefeated)
                events.Add(TacticalCombatEventDto.Turn(actor.Id.Value, actor.DisplayName));

            if (Domain.Combats.Tactical.TacticalCombat.IsHallHimlit(actor))
            {
                events.AddRange(RewriteHallDuel(combat, actor));
                break;
            }

            if (combat.TrainingBoss is not null && _effectResolver is CombatSkillEffectResolver bossEffects)
                bossEffects.ResolveTrainingBossPhases(combat, events, log);
            if (combat.ActiveCombatantId is { } active && combat.Enemies.Any(enemy => enemy.Id.Value == active && !enemy.IsDefeated))
                log.AddRange(PlayOneTurn(combat, events));
            if(_effectResolver is CombatSkillEffectResolver iceAfter){iceAfter.ResolveMinaGolemAutomatic(combat,events,log);iceAfter.ResolveMinaDarkAutomatic(combat,events,log);iceAfter.ResolveIceAutomatic(combat,events,log);}

            combat.FailIfAllAlliesDefeated();
            combat.CompleteIfAllEnemiesDefeated();

            if (combat.Status != CombatStatus.Active)
                break;

            combat.AdvanceToNextCombatant();
            events.AddRange(Runs.TacticalCombat.TacticalImpactRecorder.BuildTickEvents(combat));
            if(_effectResolver is CombatSkillEffectResolver iceNext){iceNext.ResolveMinaGolemAutomatic(combat,events,log);iceNext.ResolveMinaDarkAutomatic(combat,events,log);iceNext.ResolveIceAutomatic(combat,events,log);}
        }

        return new TacticalEnemyTurnsResult(log, events);
    }

    private static bool IsEnemyTurn(Domain.Combats.Tactical.TacticalCombat combat) =>
        combat.ActiveCombatantId is { } id && combat.Enemies.Any(e => e.Id.Value == id);

    /// <summary>Choose a legal action or advance toward the front rank.</summary>
    private IReadOnlyCollection<CombatLogEntryDto> PlayOneTurn(
        Domain.Combats.Tactical.TacticalCombat combat,
        List<TacticalCombatEventDto> events)
    {
        var log = new List<CombatLogEntryDto>();

        var actorId = combat.ActiveCombatantId!.Value;
        var actor = combat.Enemies.First(e => e.Id.Value == actorId);

        if (_effectResolver is CombatSkillEffectResolver sentinelEffects)
            sentinelEffects.ResolveSentinelPendingSeal(combat, actor, events, log);
        if (actor.IsDefeated || combat.Status != CombatStatus.Active || combat.Allies.All(x => x.IsDefeated))
            return log;
        // A passive pulse is not a cast: it neither spends the active action nor
        // consumes blindness or mana. Use the same guard/protection and replay boundary.
        if (AnnexEnemySkills.MustEmerge(actor))
        {
            var emergeObserved=combat.Allies.Concat(combat.Enemies).ToArray();
            var emergeBefore=Runs.TacticalCombat.TacticalImpactRecorder.Capture(emergeObserved,includeStateEffects:true,combat:combat);
            AnnexEnemySkills.LeaveTunnel(actor);
            var victim=combat.Allies.FirstOrDefault(SatyrTalents.Attracts)??combat.Allies.Where(a=>!a.IsDefeated).OrderBy(a=>a.CurrentVitality+a.Guard).FirstOrDefault();
            if(victim!=null)
            {
                var emergence=AnnexEnemySkills.Emerging();
                var result=_effectResolver.Resolve(combat,actor,emergence,[victim]);
                var emergeImpacts=result.PrimaryImpacts??Runs.TacticalCombat.TacticalImpactRecorder.Diff(emergeBefore,emergeObserved,result.LogEntries,combat);
                events.Add(TacticalCombatEventDto.Skill(actorId,actor.DisplayName,emergence.Key,emergence.DisplayName,victim.Id.Value,emergeImpacts,visual:"annex-emerge") with {Automatic=true});
                if(result.FollowUpEvents is {} follow)events.AddRange(follow);
                log.AddRange(result.LogEntries);
                combat.FailIfAllAlliesDefeated();
            }
            if(combat.Status!=CombatStatus.Active||actor.IsDefeated)return log;
        }
        if (actor.SourceDefinitionKey == MarshHunter.Key)
        {
            ResolveHunter(combat,actor,events,log);
            return log;
        }
        if (actor.SourceDefinitionKey == PrologueEnemySkills.SalamanderKey)
        {
            ApplySalamanderAura(combat, actor, events, log);
            if (combat.Status != CombatStatus.Active||actor.IsDefeated) return log;
        }
        if (combat.TryPassCrackedTrayEscortAction(actor))
        {
            combat.ConsumeBasicAttackRestriction();
            combat.MarkActiveCombatantActed();
            log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime, "EnemyTurnResolved",
                $"{actor.DisplayName} passe son action à la suite du signalement.", actorId, null, []));
            return log;
        }
        if (_scriptedMove?.Invoke(combat, actor) is { } authoredRank)
        {
            var previousRank = combat.RankOf(actor);
            combat.MoveActiveCombatantToRank(authoredRank);
            events.Add(TacticalCombatEventDto.Move(actorId, actor.DisplayName, authoredRank, previousRank));
            log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime, "TacticalMove",
                $"{actor.DisplayName} change de rang.", actorId, null, []));
            return log;
        }
        var prey = TacticalEnemyAi.ChooseTarget(combat, actorId);
        if (prey is null)
            return log;

        var action = ChooseAction(combat, actor, prey, out var options);
        var rank = combat.RankOf(actor);
        var canAdvance = rank != SideBattleRank.Front && !MinaCombatKit.BlocksRankMovement(actor) && !combat.ButlerIsRankLocked(actor);
        var guardSkill = TacticalBasicGuard.For(actor,combat.UsesCampaignBalance);
        var guardPlan = CanUseSkillUnderLaws(combat, actor, guardSkill)
            ? BuildPlan(combat, actor, guardSkill, actor) : null;
        if (guardPlan is not null)
        {
            options = [.. options, TacticalBasicGuard.Name];
            if (!canAdvance) action ??= guardPlan;
        }
        if (action is null)
        {
            if (canAdvance)
            {
                var nextRank = (SideBattleRank)((int)rank - 1);
                combat.MoveActiveCombatantToRank(nextRank);
                events.Add(TacticalCombatEventDto.Move(actorId, actor.DisplayName, nextRank, rank));
                log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime, "TacticalMove",
                    $"{actor.DisplayName} se rapproche.", actorId, null, []));
            }
            else
            {
                combat.ConsumeBasicAttackRestriction();
                combat.MarkActiveCombatantActed();
                log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime, "EnemyTurnResolved",
                    $"{actor.DisplayName} attend.", actorId, null, []));
            }
            return log;
        }
        var optionCooldowns = ProjectOptionCooldowns(combat, actor);
        var threatened = (action.Skill.Key == TacticalCombat.ButlerFearBow ? combat.Allies : action.Targets)
            .Where(target => target.Side != actor.Side && !target.IsDefeated)
            .Select(target => target.Id.Value).ToArray();
        // Guard and durable effects (including caster buffs or reflected damage) must
        // travel with this cast, not surface together when its whole turn queue settles.
        var observed = combat.Allies.Concat(combat.Enemies).ToArray();
        var before = Runs.TacticalCombat.TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: combat);
        if (combat.NextActionRestrictedToBasicAttack)
            combat.ConsumeBasicAttackRestriction();

        var resolution = _effectResolver.Resolve(combat, actor, action.Skill, action.Targets);
        var impacts = resolution.PrimaryImpacts ?? Runs.TacticalCombat.TacticalImpactRecorder.Diff(
            before, observed, resolution.LogEntries, combat);
        // A redirected recipient is a real target for Charge, unlike a passive
        // change to an unrelated unit that happened in the same cast.
        var chargeTargets = resolution.AllyRedirects is { Count: > 0 } redirects
            ? action.Targets.Concat(observed.Where(unit =>
                redirects.Any(redirect => redirect.ProtectorId == unit.Id.Value))).DistinctBy(unit => unit.Id).ToArray()
            : action.Targets;
        var chargeImpacts = impacts.Where(i => chargeTargets.Any(t => t.Id.Value == i.CombatantId)).ToArray();
        Runs.TacticalCombat.TacticalChargeRules.AwardUsefulAction(actor, chargeTargets, chargeImpacts);

        combat.MarkActiveCombatantActed(action.Skill);
        var seal = action.Skill.Key is TacticalCombat.SentinelSealKey or TacticalCombat.SentinelGateKey
            ? combat.ActiveSentinelSeals.SingleOrDefault(pending => pending.CasterId == actorId)
            : null;
        var sealCue = seal is null ? null : new SentinelSealDto(seal.CasterId,
            seal.Ranks.Select(SideBattleRanks.WireName).ToArray(),
            seal.SafeRank is { } safe ? SideBattleRanks.WireName(safe) : null);

        events.Add(TacticalCombatEventDto.Skill(
            actorId,
            actor.DisplayName,
            action.Skill.Key,
            action.Skill.DisplayName,
            action.TargetId,
            impacts,
            options,
            resolution.AllyRedirects,
            visual: action.Skill.Key == TacticalCombat.TrainingBossRotation ? "spin"
                : TacticalCombat.IsHallButler(actor) && TacticalBasicAttack.Is(action.Skill) ? "staff"
                : TacticalActionVisual.ForSkill(action.Skill)) with
            {
                HeroicCues = Runs.TacticalCombat.TacticalImpactRecorder.HeroicCues(resolution.LogEntries, "HeroicLastBreath", "HeroicSecondWind"),
                OptionCooldowns = optionCooldowns,
                ThreatenedTargetIds = threatened.Length > 0 && sealCue is null ? threatened : null,
                SentinelSeal = sealCue,
                MinaDetonations = Runs.TacticalCombat.TacticalImpactRecorder.ActionDetonations(resolution.LogEntries),
                HallSconcesExtinguishedBy = resolution.HallSconcesExtinguishedBy,
            });
        if (resolution.FollowUpEvents is { } followUp) events.AddRange(followUp);

        log.Add(new CombatLogEntryDto(
            OccurredAtUtc: _clock.UtcNow.UtcDateTime,
            Type: "ActionAccepted",
            Message: $"\u00ab {action.Skill.DisplayName} \u00bb lancé par {actor.DisplayName}.",
            ActorId: actorId,
            SkillKey: action.Skill.Key,
            TargetIds: [.. action.Targets.Select(t => t.Id.Value)]));

        log.AddRange(resolution.LogEntries);

        return log;
    }

    private void ResolveHunter(TacticalCombat combat,Combatant actor,List<TacticalCombatEventDto> events,List<CombatLogEntryDto> log)
    {
        int logStart=log.Count;
        var aim=MarshHunter.Aim(actor);
        var living=combat.Allies.Where(a=>!a.IsDefeated).ToArray();
        var victims=living.Where(a=>combat.RankOf(a)==aim).ToArray();
        var units=victims.Append(actor).ToArray();
        var before=Runs.TacticalCombat.TacticalImpactRecorder.Capture(units,includeStateEffects:true,combat:combat);
        if(aim==null)
        {
            var rank=living.GroupBy(a=>combat.RankOf(a)).OrderByDescending(g=>g.Count()).ThenBy(g=>g.Key).First().Key;
            MarshHunter.Signal(actor,rank,combat.UsesCampaignBalance);
        }
        else
        {
            List<(Combatant Holder,int Absorbed)> reflected=[];
            foreach(var target in victims)
            {
                long beforeWard=target.AqueousGuardConsumedTotal;
                target.ApplyDamage(combat.UsesCampaignBalance?CampaignCombatBalance.Damage(12,actor.EffectiveAttackPower,target.EffectiveDefense):Math.Max(1,actor.EffectiveAttackPower-target.EffectiveDefense));
                reflected.Add((target,(int)(target.AqueousGuardConsumedTotal-beforeWard)));
                if(target.IsDefeated){combat.RegisterCombatantDefeated();combat.OnCombatantDefeated(target.Id.Value);}
            }
            foreach(var (holder,absorbed) in reflected)
                CombatSkillEffectResolver.ResolveHizumiReflection(combat,actor,holder,absorbed,log);
            MarshHunter.Signal(actor,null,combat.UsesCampaignBalance);
        }
        string name=aim==null?"Remous":victims.Length==0?"Surgissement évité":"Surgissement";
        string key=aim==null?"skill.guette-vase.affut":"skill.guette-vase.surgissement";
        var impacts=Runs.TacticalCombat.TacticalImpactRecorder.Diff(before,units,log.Skip(logStart).ToArray(),combat).ToArray();
        events.Add(TacticalCombatEventDto.Skill(actor.Id.Value,actor.DisplayName,key,name,
            victims.FirstOrDefault()?.Id.Value??actor.Id.Value,impacts,visual:"physical"));
        log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime,"EnemyTurnResolved",name,actor.Id.Value,key,victims.Select(a=>a.Id.Value).ToArray()));
        combat.ConsumeBasicAttackRestriction();
        combat.MarkActiveCombatantActed();
        combat.FailIfAllAlliesDefeated();
    }

    private void ApplySalamanderAura(TacticalCombat combat, Combatant actor,
        List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        var victims = combat.Allies.Where(unit => !unit.IsDefeated).ToArray();
        if (victims.Length == 0) return;
        int logStart=log.Count;
        var observed=victims.Append(actor).ToArray();
        var before = Runs.TacticalCombat.TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: combat);
        List<(Combatant Holder,int Absorbed)> reflected=[];
        var affinities=new Dictionary<Guid,string>();
        foreach (var target in victims)
        {
            var amount=combat.UsesCampaignBalance?CampaignCombatBalance.Damage(CampaignCombatBalance.AuraPower,actor.EffectiveMagicAttack,target.EffectiveMagicDefense):PrologueEnemySkills.BurningAuraDamage;
            if(ElementalCombatRules.IsElemental(combat.EmotionalAffinityMatrix))
            {
                var profile=new EmotionalTypeProfileProvider().Resolve(target,combat.EmotionalAffinityMatrix);
                var outcome=DamageCalculator.Calculate(amount,EmotionalType.Fire,profile,0,1);
                amount=outcome.FinalAmount;
                if(outcome.Effectiveness!=DamageEffectiveness.Neutral)
                    affinities[target.Id.Value]=outcome.Effectiveness.ToString();
            }
            long beforeWard=target.AqueousGuardConsumedTotal;
            target.ApplyDamage(amount);
            reflected.Add((target,(int)(target.AqueousGuardConsumedTotal-beforeWard)));
            if (target.IsDefeated)
            {
                combat.RegisterCombatantDefeated();
                combat.OnCombatantDefeated(target.Id.Value);
            }
        }
        foreach(var (holder,absorbed) in reflected)
            CombatSkillEffectResolver.ResolveHizumiReflection(combat,actor,holder,absorbed,log);
        var impacts = Runs.TacticalCombat.TacticalImpactRecorder.Diff(before, observed, log.Skip(logStart).ToArray(), combat)
            .Select(impact => impact.CombatantId==actor.Id.Value?impact:impact with
            {
                Effectiveness = affinities.GetValueOrDefault(impact.CombatantId),
                PeriodicEffect = new(PrologueEnemySkills.BurningAuraName, [actor.Id.Value], PrologueEnemySkills.BurningAura)
            }).ToArray();
        events.Add(TacticalCombatEventDto.Skill(actor.Id.Value, actor.DisplayName, PrologueEnemySkills.BurningAura,
            PrologueEnemySkills.BurningAuraName, actor.Id.Value, impacts, visual: "heat-wave") with { Automatic = true });
        log.Add(new CombatLogEntryDto(_clock.UtcNow.UtcDateTime, "PassiveDamage",
            $"{actor.DisplayName} · {PrologueEnemySkills.BurningAuraName}.", actor.Id.Value,
            PrologueEnemySkills.BurningAura, victims.Select(unit => unit.Id.Value).ToArray()));
        combat.FailIfAllAlliesDefeated();
    }

    private static IReadOnlyDictionary<string, EnemySkillCooldownDto>? ProjectOptionCooldowns(
        TacticalCombat combat, Combatant actor)
    {
        if (combat.CooldownsOf(actor.Id.Value).Count == 0) return null;
        var active = actor.Skills.GroupBy(skill => skill.DisplayName, StringComparer.Ordinal)
            .Select(group => (Name: group.Key, Cooldown: group.Select(skill =>
                new EnemySkillCooldownDto(combat.RemainingCooldown(actor.Id.Value, skill.Key), skill.Cooldown))
                .OrderBy(cooldown => cooldown.Remaining).First()))
            .Where(option => option.Cooldown.Remaining > 0)
            .ToDictionary(option => option.Name, option => option.Cooldown, StringComparer.Ordinal);
        return active.Count == 0 ? null : active;
    }

    /// <summary>
    /// La compétence offensive ou utilitaire la plus adaptée que l'ennemi peut utiliser.
    /// Priorise les soins et protections nécessaires, puis l'action offensive la plus forte.
    /// Les zones et les camps passent par les mêmes règles que les actions du joueur.
    /// </summary>
    private EnemySkillPlan? ChooseAction(
        Domain.Combats.Tactical.TacticalCombat combat, Combatant actor, Combatant prey,
        out IReadOnlyList<string> options)
    {
        options = [];
        if(actor.SourceDefinitionKey==GhostEnemySkills.Ghost)
        {
            foreach(var s in actor.Skills.Where(s=>CanUseSkillUnderLaws(combat,actor,s))
                .OrderByDescending(s=>s.Key==GhostEnemySkills.Summon))
            {
                if(s.Key==GhostEnemySkills.Summon&&!combat.CanSummonGhostSoldier(actor))continue;
                var target=s.TargetingType=="Self"?actor:combat.Allies.Where(e=>!e.IsDefeated&&!e.StatusEffects.Any(st=>st.Key==GhostEnemySkills.Curse))
                    .OrderByDescending(e=>e.MaxVitality).FirstOrDefault();
                if(target!=null&&BuildPlan(combat,actor,s,target) is {} plan){options=[s.DisplayName];return plan;}
            }
            return FallbackBasic(combat,actor,prey,ref options);
        }
        if (AnnexEnemySkills.IsSpecies(actor.SourceDefinitionKey))
        {
            var candidates=actor.Skills.Where(s=>CanUseSkillUnderLaws(combat,actor,s))
                .Where(s=>s.Key!=AnnexEnemySkills.Stones||AnnexEnemySkills.StoneCount(actor)>0).ToArray();
            var heal=candidates.FirstOrDefault(s=>s.EffectType=="Heal");
            var wounded=combat.Enemies.Where(e=>!e.IsDefeated&&e.CurrentVitality<=e.MaxVitality*.80)
                .OrderBy(e=>e.CurrentVitality/(double)e.MaxVitality).FirstOrDefault();
            if(heal!=null&&wounded!=null&&BuildPlan(combat,actor,heal,wounded) is {} healing)
            {options=[heal.DisplayName];return healing;}
            foreach(var s in candidates.Where(s=>s.EffectType!="Heal"))
            {
                var target=s.TargetingType=="Self"?actor:prey;
                if(s.Key==AnnexEnemySkills.Toxic)
                    target=combat.Allies.Where(e=>!e.IsDefeated&&!e.StatusEffects.Any(st=>st.Key==AnnexEnemySkills.Poison))
                        .OrderByDescending(e=>e.MaxVitality).FirstOrDefault()??prey;
                if(BuildPlan(combat,actor,s,target) is {} plan){options=[s.DisplayName];return plan;}
            }
            return FallbackBasic(combat,actor,prey,ref options);
        }
        if (actor.SourceDefinitionKey == PrologueEnemySkills.WatcherKey)
        {
            var skill = actor.Skills.FirstOrDefault(s => s.Key == PrologueEnemySkills.Disappear);
            if (skill != null && !PrologueEnemySkills.IsDisappeared(actor) && CanUseSkillUnderLaws(combat, actor, skill)
                && BuildPlan(combat, actor, skill, actor) is { } plan)
            {
                options = [skill.DisplayName];
                return plan;
            }
            return FallbackBasic(combat, actor, prey, ref options);
        }
        if (TacticalCombat.IsHallButler(actor))
            return ChooseButlerAction(combat, actor, prey, out options) ?? FallbackBasic(combat, actor, prey, ref options);
        if (TacticalCombat.IsHallPlateau(actor))
            return ChoosePlateauAction(combat, actor, prey, out options) ?? FallbackBasic(combat, actor, prey, ref options);
        if (TacticalCombat.IsHallSentinel(actor))
        {
            var plans = DeveloperSentinelTraining.Candidates(combat, actor)
                .Where(candidate => CanUseSkillUnderLaws(combat, actor, candidate.Skill)
                    && !string.Equals(candidate.Skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase))
                .Select(candidate => BuildPlan(combat, actor, candidate.Skill, candidate.Target))
                .OfType<EnemySkillPlan>().ToArray();
            options = plans.Select(plan => plan.Skill.DisplayName).Distinct().ToArray();
            return plans.FirstOrDefault() ?? FallbackBasic(combat, actor, prey, ref options);
        }
        if (TacticalCombat.IsHallWatcher(actor))
            return ChooseWatcherAction(combat, actor, prey, out options) ?? FallbackBasic(combat, actor, prey, ref options);
        if (TacticalCombat.IsTrainingBoss(actor))
        {
            var rank = combat.RankOf(actor);
            var priorities = combat.Allies.Where(unit => !unit.IsDefeated)
                .OrderBy(unit => unit.CurrentVitality + unit.Guard)
                .ThenBy(unit => unit.EffectiveDefense)
                .ThenBy(unit => combat.PositionOf(unit.Id.Value).Slot).ToArray();
            var plans = actor.Skills.Where(skill => CanUseSkillUnderLaws(combat, actor, skill))
                .Where(skill => skill.Key == DeveloperBossTraining.Sweep.Key ? rank == SideBattleRank.Front
                    : rank != SideBattleRank.Front || !TacticalCombat.HasTrainingBossTalent(actor, 2))
                .Select(skill => priorities
                    .Where(unit => skill.Key != TacticalCombat.TrainingBossRotation || combat.RankOf(unit) == SideBattleRank.Middle)
                    .Select(unit => BuildPlan(combat, actor, skill, unit)).FirstOrDefault(plan => plan is not null))
                .OfType<EnemySkillPlan>().ToArray();
            options = plans.Select(plan => plan.Skill.DisplayName).ToArray();
            return plans.FirstOrDefault(plan => plan.Skill.Key == TacticalCombat.TrainingBossRotation)
                ?? plans.FirstOrDefault() ?? FallbackBasic(combat, actor, prey, ref options);
        }
        var scripted = _bossBehaviors.FirstOrDefault(behavior =>
                string.Equals(behavior.BossKey, actor.SourceKey, StringComparison.OrdinalIgnoreCase))
            ?.DecideAction(new BossDecisionContext(combat, actor));
        if (scripted is not null)
        {
            var scriptedSkill = actor.Skills.FirstOrDefault(skill =>
                string.Equals(skill.Key, scripted.SkillKey, StringComparison.OrdinalIgnoreCase)
                && CanUseSkillUnderLaws(combat, actor, skill));
            var scriptedTarget = scripted.TargetIds
                .Select(id => combat.Allies.Concat(combat.Enemies)
                    .FirstOrDefault(candidate => candidate.Id.Value == id && !candidate.IsDefeated))
                .FirstOrDefault(candidate => candidate is not null);
            if (scriptedSkill is not null && scriptedTarget is not null)
            {
                var plan = BuildPlan(combat, actor, scriptedSkill, scriptedTarget);
                if (plan is not null)
                {
                    options = [plan.Skill.DisplayName];
                    return plan;
                }
            }
        }

        var offensivePlans = actor.Skills
            .Where(s => CanUseSkillUnderLaws(combat, actor, s))
            .Where(s => string.IsNullOrWhiteSpace(combat.ForgottenSkillKey)
                        || !string.Equals(
                            s.Key,
                            combat.ForgottenSkillKey,
                            StringComparison.OrdinalIgnoreCase))
            .Where(s => SideBattleTargeting.IsHostile(s.TargetingType))
            .Select(skill => ChooseOffensiveCenter(combat, actor, prey, skill))
            .Where(p => p is not null)
            .Cast<EnemySkillPlan>()
            .ToList();

        var utilityPlans = RankUtilityPlans(combat, actor, offensivePlans.Count > 0);
        options = [.. offensivePlans.Concat(utilityPlans)
            .Select(plan => plan.Skill.DisplayName)
            .Distinct(StringComparer.Ordinal)];
        if (utilityPlans.Count > 0)
            return utilityPlans[0];

        return offensivePlans
            .OrderByDescending(p => SkillPriority(actor, p.Skill))
            .ThenBy(p => p.Skill.Key, StringComparer.Ordinal)
            .FirstOrDefault() ?? FallbackBasic(combat, actor, prey, ref options);
    }

    private static EnemySkillPlan? FallbackBasic(TacticalCombat combat, Combatant actor, Combatant prey,
        ref IReadOnlyList<string> options)
    {
        if (!CanUseSkillUnderLaws(combat, actor, TacticalBasicAttack.Descriptor)) return null;
        var plan = ChooseOffensiveCenter(combat, actor, prey, TacticalBasicAttack.Descriptor);
        if (plan is not null) options = [.. options, TacticalBasicAttack.Descriptor.DisplayName];
        return plan;
    }

    private static EnemySkillPlan? ChooseButlerAction(TacticalCombat combat, Combatant actor, Combatant prey,
        out IReadOnlyList<string> options)
    {
        var candidates = actor.Skills.Where(skill => CanUseSkillUnderLaws(combat, actor, skill)
            && !string.Equals(skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase)
            && (skill.Key != TacticalCombat.ButlerCall || combat.OpenEnemySlots > 0))
            .Select(skill =>
            {
                var target = skill.Key == TacticalCombat.ButlerTea
                    ? combat.Enemies.Where(ally => !ally.IsDefeated && ally.CurrentVitality * 4 <= ally.MaxVitality * 3)
                        .OrderBy(ally => (decimal)ally.CurrentVitality / ally.MaxVitality).FirstOrDefault() ?? prey
                    : actor;
                return BuildPlan(combat, actor, skill, target);
            }).OfType<EnemySkillPlan>().ToArray();
        options = candidates.Select(plan => plan.Skill.DisplayName).ToArray();
        // No authored action or target priority: rotate the legal techniques.
        return candidates.Length == 0 ? null
            : candidates[(Math.Max(1, combat.ActivationCounts.GetValueOrDefault(actor.Id.Value)) - 1) % candidates.Length];
    }

    private static EnemySkillPlan? ChooseWatcherAction(TacticalCombat combat, Combatant actor, Combatant prey,
        out IReadOnlyList<string> options)
    {
        var enlightened = TacticalCombat.WatcherTalent(actor, "Clairvoyance", 1);
        var inquisitor = TacticalCombat.WatcherTalent(actor, "Inquisition", 1);
        var locked = TacticalCombat.WatcherStatus(actor, TacticalCombat.WatcherFocus)?.FirstStackSourceId;
        if (inquisitor && locked is null)
        {
            locked = prey.Id.Value;
            combat.ApplyWatcherStatus(actor, prey, TacticalCombat.WatcherFocus, "Cible de l’Inquisition", 1);
        }
        var opponents = combat.Allies.Where(unit => !unit.IsDefeated)
            .OrderByDescending(unit => enlightened ? TacticalCombat.WatcherThreat(unit) : 0)
            .ThenByDescending(unit => enlightened ? Math.Max(unit.EffectiveAttackPower, unit.EffectiveMagicAttack) : 0)
            .ThenByDescending(unit => inquisitor && unit.Id.Value == locked)
            .ThenByDescending(unit => unit.Id == prey.Id)
            .ThenBy(unit => unit.CurrentVitality)
            .ThenBy(unit => combat.PositionOf(unit.Id.Value).Slot).ToArray();
        var companions = combat.Enemies.Where(unit => unit != actor && !unit.IsDefeated)
            .OrderBy(unit => unit.CurrentVitality / (decimal)unit.MaxVitality).ToArray();

        var skills = actor.Skills.Where(skill => CanUseSkillUnderLaws(combat, actor, skill)
            && !string.Equals(skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase)).ToArray();
        var plans = new List<EnemySkillPlan>();
        var midSentence = opponents.FirstOrDefault() is { } primary
            && TacticalCombat.WatcherStatus(primary, TacticalCombat.WatcherMark) is not null;
        var priorities = midSentence
            ? new[] { TacticalCombat.WatcherWard, TacticalCombat.WatcherVigil, TacticalCombat.WatcherSight,
                TacticalCombat.WatcherInquisition, TacticalCombat.WatcherLantern, TacticalCombat.WatcherAttack }
            : new[] { TacticalCombat.WatcherWard, TacticalCombat.WatcherVigil, TacticalCombat.WatcherSight,
                TacticalCombat.WatcherLantern, TacticalCombat.WatcherInquisition, TacticalCombat.WatcherAttack };
        foreach (var key in priorities)
        {
            if (skills.FirstOrDefault(skill => skill.Key == key) is not { } skill)
                continue;
            IEnumerable<Combatant> centers = key switch
            {
                TacticalCombat.WatcherWard => companions.Where(unit => combat.WatcherProtector(unit) is null),
                TacticalCombat.WatcherVigil => companions.Length > 0
                    && actor.CurrentVitality * 2 <= actor.MaxVitality
                    && TacticalCombat.WatcherStatus(actor, TacticalCombat.WatcherSacrifice) is null ? [actor] : [],
                TacticalCombat.WatcherSight => opponents.Take(1)
                    .Where(unit => TacticalCombat.WatcherStatus(unit, TacticalCombat.WatcherMarkedBySight) is null),
                TacticalCombat.WatcherLantern => opponents.Where(unit =>
                    TacticalCombat.WatcherStatus(unit, "hall.watcher.blue-fire") is null),
                _ => opponents,
            };
            var plan = centers.Select(unit => BuildPlan(combat, actor, skill, unit)).FirstOrDefault(p => p is not null);
            if (plan is not null) plans.Add(plan);
        }
        options = plans.Select(plan => plan.Skill.DisplayName).ToArray();
        return plans.FirstOrDefault();
    }

    private static EnemySkillPlan? ChooseOffensiveCenter(TacticalCombat combat, Combatant actor, Combatant prey,
        CombatantSkill skill)
    {
        var preferCoverage = skill.Tags.Contains(PreferCoverage, StringComparer.Ordinal);
        var preferUnmarked = skill.Tags.Contains(PreferUnmarkedTargets, StringComparer.Ordinal);
        var effectKeys = preferUnmarked
            ? skill.StatusEffects.Where(effect => !effect.AppliesToActor).Select(effect => effect.Key).ToArray() : [];

        var centers = SideBattleTargeting.LegalCenters(combat, actor, skill);
        if (!preferCoverage && effectKeys.Length == 0)
            return centers.OrderBy(target => target.Id == prey.Id ? 0 : 1)
                .ThenBy(target => target.CurrentVitality)
                .ThenBy(target => target.Id.Value)
                .Select(target => BuildPlan(combat, actor, skill, target))
                .FirstOrDefault(plan => plan is not null);

        return centers.Select(target => (Target: target, Plan: BuildPlan(combat, actor, skill, target)))
            .Where(candidate => candidate.Plan is not null)
            .OrderByDescending(candidate => preferCoverage ? candidate.Plan!.Targets.Count : 0)
            .ThenByDescending(candidate => effectKeys.Length == 0 ? 0 : candidate.Plan!.Targets.Count(target =>
                effectKeys.Any(key => !target.StatusEffects.Any(active =>
                    active.Key == key && !active.IsExpired(combat.StatusClockFor(target.Id.Value))))))
            .ThenBy(candidate => candidate.Target.Id == prey.Id ? 0 : 1)
            .ThenBy(candidate => candidate.Target.CurrentVitality)
            .ThenBy(candidate => candidate.Target.Id.Value)
            .Select(candidate => candidate.Plan)
            .FirstOrDefault();
    }

    private static bool IsGuard(CombatantSkill skill) => skill.SkillType == "Guard" || skill.EffectType == "Guard";

    private static double SkillPriority(
        Combatant actor,
        CombatantSkill skill)
    {
        var familyAggression = actor.Archetype.ToLowerInvariant() switch
        {
            "rupture" or "skirmisher" or "bruiser" => 1.15,
            "support" or "guard" => 0.9,
            _ => 1.0
        };
        return skill.BasePower * familyAggression;
    }

    private static EnemySkillPlan? BuildPlan(
        TacticalCombat combat,
        Combatant actor,
        CombatantSkill skill,
        Combatant intendedTarget)
    {
        if (combat.RemainingCooldown(actor.Id.Value, skill.Key) > 0)
            return null;
        if (CombatSkillEffectResolver.EffectiveChargeCost(combat,actor,skill) > actor.Charge)
            return null;

        var center = skill.TargetingType == "Self" || skill.TacticalAreaShape == TacticalAreaShape.Map
            ? actor.Id.Value
            : intendedTarget.Id.Value;
        var targets = SideBattleTargeting.ResolveTargets(combat, actor, skill, center);
        if (targets.Count == 0 || (IsGuard(skill) && targets.All(target => target.Guard > 0)))
            return null;
        if(actor.Mana<CombatSkillEffectResolver.EffectiveManaCost(combat,actor,skill,targets.First()))
            return null;
        return new EnemySkillPlan(skill, center, targets);
    }

    /// <summary>
    /// Énumère les options utilitaires pertinentes, dans le même ordre de priorité (O-009).
    /// </summary>
    private IReadOnlyList<EnemySkillPlan> RankUtilityPlans(
        TacticalCombat combat,
        Combatant actor,
        bool hasOffensiveSkills)
    {
        var allies = combat.Enemies.Where(e => !e.IsDefeated).ToList();
        var utilitySkills = actor.Skills
            .Where(s => !string.Equals(s.Key, TacticalBasicGuard.LegacyKey, StringComparison.OrdinalIgnoreCase))
            .Where(s => CanUseSkillUnderLaws(combat, actor, s))
            .Where(s => string.IsNullOrWhiteSpace(combat.ForgottenSkillKey)
                        || !string.Equals(
                            s.Key,
                            combat.ForgottenSkillKey,
                            StringComparison.OrdinalIgnoreCase))
            .Where(s => !SideBattleTargeting.IsHostile(s.TargetingType))
            .ToList();

        var wounded = allies
            .Where(e => e.CurrentVitality <= e.MaxVitality * HealThreshold)
            .OrderBy(e => e.CurrentVitality / (double)e.MaxVitality)
            .ThenBy(e => e.Id.Value)
            .ToList();
        var exposed = allies.Where(e => e.Guard == 0).OrderBy(e => e.Id.Value).ToList();

        IEnumerable<EnemySkillPlan> PlansFor(IEnumerable<CombatantSkill> skills, IReadOnlyList<Combatant> candidates) =>
            skills.Select(skill => candidates.Select(target => BuildPlan(combat, actor, skill, target))
                    .FirstOrDefault(plan => plan is not null))
                .OfType<EnemySkillPlan>();

        var preferred = PlansFor(utilitySkills.Where(s => s.SkillType == "Heal" || s.EffectType == "Heal"), wounded)
            .Concat(PlansFor(utilitySkills.Where(IsGuard), exposed))
            .ToArray();
        if (preferred.Length > 0)
            return preferred;

        if (hasOffensiveSkills || combat.RankOf(actor) != SideBattleRank.Front)
            return [];

        return utilitySkills
            .Select(s => BuildPlan(combat, actor, s, actor))
            .OfType<EnemySkillPlan>()
            .OrderByDescending(p => p.Skill.BasePower)
            .ThenBy(p => p.Skill.Key, StringComparer.Ordinal)
            .ToArray();
    }

    private static bool CanUseSkillUnderLaws(
        TacticalCombat combat,
        Combatant actor,
        CombatantSkill skill)
    {
        if (combat.NextActionRestrictedToBasicAttack
            && !TacticalBasicAttack.IsAnyBasicKey(skill.Key))
        {
            return false;
        }

        return !combat.IsAttackBlockedByTapisPropre(actor, skill);
    }
}
