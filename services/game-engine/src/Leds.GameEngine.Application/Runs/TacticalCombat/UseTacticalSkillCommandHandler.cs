using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.PalaceLaws;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>Validates an allied skill against the formations, then resolves and advances the turn.</summary>
public sealed class UseTacticalSkillCommandHandler
    : IRequestHandler<UseTacticalSkillCommand, TacticalCombatResponse>
{
    private readonly IRunRepository _runRepository;
    private readonly ICombatSkillEffectResolver _effectResolver;
    private readonly ICombatResolutionService _combatResolution;
    private readonly IRewardOfferRepository _rewardOfferRepository;
    private readonly IClock _clock;
    private readonly ITacticalEnemyTurnDriver? _enemyTurns;

    public UseTacticalSkillCommandHandler(
        IRunRepository runRepository,
        ICombatSkillEffectResolver effectResolver,
        ICombatResolutionService combatResolution,
        IRewardOfferRepository rewardOfferRepository,
        IClock clock,
        ITacticalEnemyTurnDriver? enemyTurns = null)
    {
        _runRepository = runRepository;
        _effectResolver = effectResolver;
        _combatResolution = combatResolution;
        _rewardOfferRepository = rewardOfferRepository;
        _clock = clock;
        _enemyTurns = enemyTurns;
    }

    public async Task<TacticalCombatResponse> Handle(
        UseTacticalSkillCommand request,
        CancellationToken cancellationToken)
    {
        var run = await _runRepository.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);

        var combat = run.RequireActiveTacticalCombat();
        var (reward, logs, events) = await ExecuteAsync(run, combat, request, cancellationToken);
        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, reward, cancellationToken);

        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            logs, events);
    }

    internal async Task<(RewardOffer? Reward, IReadOnlyCollection<CombatLogEntryDto> Logs,
        IReadOnlyList<TacticalCombatEventDto> Events)> ExecuteAsync(Run run,
        Domain.Combats.Tactical.TacticalCombat combat, UseTacticalSkillCommand request, CancellationToken cancellationToken)
    {

        var actorId = combat.ActiveCombatantId
            ?? throw new DomainException("No combatant is currently active.");

        var actor = combat.Allies.Concat(combat.Enemies)
            .FirstOrDefault(c => c.Id.Value == actorId)
            ?? throw new DomainException($"Combatant '{actorId}' is not part of this combat.");

        if (actor.IsDefeated || actor.Side != CombatantSide.Player
            || (request.ActorId is { } expected && expected != actorId))
            throw new ConflictException("Ce combattant n’a plus la main.");

        if (combat.TurnStateOf(actorId).HasActed)
            throw new ConflictException("This combatant has already acted this turn.");

        if (CharacterArts.IsCombatArtKey(request.SkillKey))
        {
            // Arts have their own targeting, cost and per-character allowance.
            // They are not skills in the fighter's learned talent tree.
            var art=CombatArtActions.Resolve(run,combat,actor,request.SkillKey,request.TargetCombatantId,request.ChosenRegister);
            TacticalChargeRules.AwardUsefulAction(actor,art.Targets,art.Event.Impacts);
            combat.MarkActiveCombatantActed();
            var followingArt=SideBattleTurn.Apply(combat,_enemyTurns);
            TacticalCombatEventDto[] artEvents=[art.Event,..followingArt.Events];
            CombatDamageRecorder.Record(combat,artEvents);
            var artReward=await SettleAsync(run,combat,cancellationToken);
            var artLog=new CombatLogEntryDto(_clock.UtcNow.UtcDateTime,"ArtUsed",
                $"{actor.DisplayName} utilise l’Art « {art.Event.SkillName} ».",
                actorId,request.SkillKey,art.Targets.Select(t=>t.Id.Value).ToArray());
            return (artReward,[artLog,..followingArt.LogEntries],artEvents);
        }

        var isBasicAttack = request.SkillKey == TacticalBasicAttack.Key;
        var isBasicGuard = request.SkillKey is TacticalBasicGuard.Key or TacticalBasicGuard.LegacyKey;
        var isNativeAction = isBasicAttack || isBasicGuard;
        var skill = isBasicAttack ? TacticalBasicAttack.For(actor)
            : isBasicGuard ? TacticalBasicGuard.For(actor,combat.UsesCampaignBalance) : actor.Skills.FirstOrDefault(s =>
            string.Equals(s.Key, request.SkillKey, StringComparison.Ordinal))
            ?? throw new DomainException(
                $"'{actor.DisplayName}' does not know skill '{request.SkillKey}'.");

        if (skill.Key == Domain.Combats.Tactical.TacticalCombat.LastOathSkillKey
            && combat.LastOathUnavailableReason(actor) is { } oathRestriction)
            throw new ConflictException(oathRestriction);

        if (skill.Key == ThomasTalents.Alteration)
        {
            if (request.ChosenRegister is not { } choice || !ThomasTalents.SelectableElements(combat.EmotionalAffinityMatrix).Contains(choice, StringComparer.OrdinalIgnoreCase))
                throw new ConflictException("Choisis un élément valide pour Altération.");
            skill = skill.WithEmotionalRegister(EmotionalTypeCode.ParseRequired(choice, "Altération"));
        }
        else if (request.ChosenRegister is not null)
            throw new ConflictException("Seule Altération peut choisir un registre.");

        if (!isNativeAction && !string.IsNullOrWhiteSpace(combat.ForgottenSkillKey)
            && string.Equals(
                skill.Key,
                combat.ForgottenSkillKey,
                StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException(
                $"Loi de l’Oubli Partiel : « {skill.DisplayName} » est oubliée pour cet étage.");
        }

        if (combat.IsAttackBlockedByTapisPropre(actor, skill))
        {
            throw new ConflictException(
                "Loi du Tapis Propre : la première activation ne peut pas être une attaque.");
        }

        if (combat.NextActionRestrictedToBasicAttack
            && !TacticalBasicAttack.IsAnyBasicKey(skill.Key))
        {
            throw new ConflictException(
                "Loi de l'Éloge Funèbre : seule une attaque basique est permise après une mort.");
        }

        if (combat.RemainingCooldown(actorId, skill.Key) > 0)
            throw new ConflictException(
                $"« {skill.DisplayName} » est encore en recharge pour "
                + $"{combat.RemainingCooldown(actorId, skill.Key)} activation(s).");

        var target = skill.TargetingType == "Self" || skill.TacticalAreaShape == TacticalAreaShape.Map
            ? actorId
            : request.TargetCombatantId;
        var targets = SideBattleTargeting.ResolveTargets(combat, actor, skill, target);

        if (target is null || targets.Count == 0)
            throw new ConflictException("Aucune cible valide dans la zone visée.");

        var effectiveManaCost = isNativeAction ? 0
            : CombatSkillEffectResolver.EffectiveManaCost(combat, actor, skill, targets.First());
        if(skill.Key==MinaDarkTalents.VowsSkill&&actor.CurrentVitality<=MinaDarkTalents.VowCost(actor))throw new ConflictException("PV insuffisants.");
        if(actor.Mana < effectiveManaCost)
            throw new ConflictException("Mana insuffisant.");

        // Relevé avant résolution : le noyau partagé n'annonce pas ses chiffres, on les mesure.
        var observed = combat.Allies.Concat(combat.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: combat);

        if (combat.NextActionRestrictedToBasicAttack)
            combat.ConsumeBasicAttackRestriction();
        var leapingStrike = targets.Any(candidate => SideBattleTargeting.IsLeapingStrike(combat, actor, skill, candidate));
        var presentationSkill = skill.Key == MinaCombatKit.StandProud
            && targets.First().Side == actor.Side
            ? MinaCombatKit.StandProudHealing(skill)
            : skill;
        var resolution = _effectResolver.Resolve(combat, actor, skill, targets);
        var logEntries = new List<CombatLogEntryDto>(resolution.LogEntries);
        var events = new List<TacticalCombatEventDto>();

        if (resolution.PrimaryEvents is { } primaryEvents)
        {
            // Damage numbers stay attached to their own hit. Charge is still paid once
            // per useful target, as for any single action, regardless of strike count.
            var chargeImpacts = primaryEvents.SelectMany(cast => cast.Impacts)
                .Where(impact => targets.Any(t => t.Id.Value == impact.CombatantId))
                .GroupBy(impact => impact.CombatantId)
                .Select(group => group.Last() with
                {
                    VitalityDelta = group.Sum(impact => impact.VitalityDelta),
                    Defeated = group.Any(impact => impact.Defeated),
                }).ToArray();
            TacticalChargeRules.AwardUsefulAction(actor, targets, chargeImpacts);
            events.AddRange(primaryEvents);
        }
        else
        {
            var impacts = resolution.PrimaryImpacts ?? TacticalImpactRecorder.Diff(before, observed, resolution.LogEntries, combat);
            var chargeTargets = resolution.AllyRedirects is { Count: > 0 } redirects
                ? targets.Concat(observed.Where(unit => redirects.Any(redirect => redirect.ProtectorId == unit.Id.Value)))
                    .DistinctBy(unit => unit.Id).ToArray()
                : targets;
            var chargeImpacts = impacts.Where(impact => chargeTargets.Any(t => t.Id.Value == impact.CombatantId)).ToArray();
            TacticalChargeRules.AwardUsefulAction(actor, chargeTargets, chargeImpacts);
            events.Add(TacticalCombatEventDto.Skill(
                actorId,
                actor.DisplayName,
                skill.Key,
                skill.DisplayName,
                target.Value,
                impacts, allyRedirects: resolution.AllyRedirects,
                visual: leapingStrike ? TacticalActionVisual.Leap
                    : TacticalActionVisual.ForSkill(presentationSkill, TacticalActionVisual.MainWeaponKey(run.PlayerSnapshot, combat, actor), actor))
                with
                {
                    HeroicCues = TacticalImpactRecorder.HeroicCues(resolution.LogEntries, "HeroicLanding"),
                    HallSconcesExtinguishedBy = resolution.HallSconcesExtinguishedBy,
                    ThreatenedTargetIds=skill.TacticalAreaShape==TacticalAreaShape.Map?targets.Select(t=>t.Id.Value).ToArray():null,
                    MinaWindEcho=skill.Key==MinaCombatKit.StandProud&&presentationSkill.SkillType!="Heal"&&MinaWindTalents.Has(actor,1),
                    MinaSupportId=impacts.Any(i=>!i.Missed&&!i.Dodged&&(i.VitalityDelta>0||i.GuardAbsorbed>0||i.AppliedEffects is {Count:>0}))?MinaEarthTalents.Materializer(combat,actor,skill)?.Id.Value:null,
                });
        }

        var directEvents = events.ToArray();
        if (resolution.FollowUpEvents is { } ownFollowUp) events.AddRange(ownFollowUp);
        var scanned = resolution.LogEntries.Where(entry => entry.Type == CombatSkillEffectResolver.ThomasScanLog)
            .SelectMany(entry => entry.TargetIds).ToHashSet();
        foreach (var unit in combat.Enemies.Where(enemy => scanned.Contains(enemy.Id.Value)))
        {
            if (Domain.Combats.Tactical.TacticalCombat.IsHallHimlit(unit))
                events.Add(new("HimlitAnalysisObscured", unit.Id.Value, unit.DisplayName, null, null, actorId, []));
            else if (ThomasTalents.Has(actor, 1, 5))
                run.LearnAnalyzedEnemy(unit.SourceDefinitionKey);
        }
        AppendMutualStrike(combat, actor, targets, directEvents, events, logEntries);

        // A copy must have a legal target before spending the one trigger.
        if (!combat.Enemies.Any(Domain.Combats.Tactical.TacticalCombat.IsHallHimlit) && combat.MiroirEnabled && !combat.HasMirrorTriggered && !isNativeAction
            && PalaceMirrorRules.OffensiveCopy(skill, actor, targets) is { } mirrorSkill
            && combat.GetFastestLivingEnemy() is { } mirror)
        {
            var center = SideBattleTargeting.LegalCenters(combat, mirror, mirrorSkill)
                .OrderBy(candidate => combat.DistanceBetween(mirror.Id.Value, candidate.Id.Value))
                .ThenBy(candidate => candidate.Id.Value)
                .FirstOrDefault();
            var mirrorTargets = SideBattleTargeting.ResolveTargets(combat, mirror, mirrorSkill, center?.Id.Value);

            if (center is not null && mirrorTargets.Count > 0 && combat.TryConsumeMirrorTrigger(actor))
            {
                var mirrorBefore = TacticalImpactRecorder.Capture(observed, includeStateEffects: true, combat: combat);
                var mirrorResolution = _effectResolver.Resolve(
                    combat,
                    mirror,
                    mirrorSkill,
                    mirrorTargets);
                var mirrorImpacts = mirrorResolution.PrimaryImpacts ?? TacticalImpactRecorder.Diff(
                    mirrorBefore,
                    observed,
                    mirrorResolution.LogEntries,
                    combat);
                logEntries.Add(new CombatLogEntryDto(
                    _clock.UtcNow.UtcDateTime,
                    "PalaceLaw",
                    $"Loi du Miroir : {mirror.DisplayName} répète « {skill.DisplayName} ».",
                    mirror.Id.Value,
                    skill.Key,
                    [.. mirrorTargets.Select(candidate => candidate.Id.Value)]));
                logEntries.AddRange(mirrorResolution.LogEntries);
                events.Add(TacticalCombatEventDto.Skill(
                    mirror.Id.Value,
                    mirror.DisplayName,
                    skill.Key,
                    skill.DisplayName,
                    mirrorSkill.TacticalAreaShape == TacticalAreaShape.Map ? mirror.Id.Value : mirrorTargets.First().Id.Value,
                    mirrorImpacts,
                    allyRedirects: mirrorResolution.AllyRedirects,
                    visual: TacticalActionVisual.ForSkill(mirrorSkill)) with
                {
                    MinaDetonations = TacticalImpactRecorder.ActionDetonations(mirrorResolution.LogEntries),
                    HallSconcesExtinguishedBy = mirrorResolution.HallSconcesExtinguishedBy,
                });
                if (mirrorResolution.FollowUpEvents is { } followUp) events.AddRange(followUp);
            }
        }

        combat.MarkActiveCombatantActed(skill);

        var following = SideBattleTurn.Apply(combat, _enemyTurns);
        logEntries.AddRange(following.LogEntries);
        events.AddRange(following.Events);

        CombatDamageRecorder.Record(combat, events);
        var rewardOffer = await SettleAsync(run, combat, cancellationToken);

        var actionEntry = new CombatLogEntryDto(
            OccurredAtUtc: _clock.UtcNow.UtcDateTime,
            Type: "ActionAccepted",
            Message: $"« {skill.DisplayName} » lancé par {actor.DisplayName}.",
            ActorId: actorId,
            SkillKey: skill.Key,
            TargetIds: [.. targets.Select(t => t.Id.Value)]);

        return (rewardOffer, [actionEntry, .. logEntries], events);
    }

    private void AppendMutualStrike(Domain.Combats.Tactical.TacticalCombat battle, Combatant actor,
        IReadOnlyCollection<Combatant> targets, IReadOnlyList<TacticalCombatEventDto> direct,
        List<TacticalCombatEventDto> events, List<CombatLogEntryDto> log)
    {
        var thomas = battle.Allies.FirstOrDefault(ThomasTalents.IsThomas);
        if (thomas is null || actor.IsDefeated
            || ThomasTalents.Effect(thomas, ThomasTalents.LinkEffect)?.FirstStackSourceId is not { } partnerId) return;
        var supporter = actor == thomas ? battle.Allies.FirstOrDefault(ally => ally.Id.Value == partnerId)
            : actor.Id.Value == partnerId ? thomas : null;
        if (supporter is not { CanPerformRiposte: true }) return;
        var damaged = direct.SelectMany(cast => cast.Impacts)
            .Where(hit => !hit.Missed && ((!hit.VitalityCapacityOnly && hit.VitalityDelta > 0) || hit.GuardAbsorbed > 0))
            .Select(hit => hit.CombatantId).ToHashSet();
        var target = targets.FirstOrDefault(unit => unit.Side == CombatantSide.Enemy && !unit.IsDefeated
            && damaged.Contains(unit.Id.Value));
        if (target is null) return;

        var strike = ThomasTalents.MutualStrike(supporter != thomas && ThomasTalents.Has(thomas, 2, 3));
        var observed = battle.Allies.Concat(battle.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(observed, true, battle);
        var reaction = _effectResolver.Resolve(battle, supporter, strike, [target]);
        log.AddRange(reaction.LogEntries);
        events.Add(TacticalCombatEventDto.Skill(supporter.Id.Value, supporter.DisplayName, strike.Key,
            strike.DisplayName, target.Id.Value, reaction.PrimaryImpacts
                ?? TacticalImpactRecorder.Diff(before, observed, reaction.LogEntries, battle),
            allyRedirects: reaction.AllyRedirects, visual: "fist") with
            {
                Automatic = true,
                MinaDetonations = TacticalImpactRecorder.ActionDetonations(reaction.LogEntries),
                HallSconcesExtinguishedBy = reaction.HallSconcesExtinguishedBy,
            });
        if (reaction.FollowUpEvents is { } followUp) events.AddRange(followUp);
    }

    /// <summary>Copies protagonist resources back into the run and settles any terminal outcome.</summary>
    private async Task<RewardOffer?> SettleAsync(
        Run run,
        Domain.Combats.Tactical.TacticalCombat combat,
        CancellationToken cancellationToken)
    {
        var protagonist = combat.Protagonist;
        if (protagonist is not null)
        {
            run.SyncProtagonistCombatResources(protagonist);
        }

        return await _combatResolution.ApplyOutcomeAsync(
            run, combat, _clock.UtcNow, cancellationToken);
    }
}
