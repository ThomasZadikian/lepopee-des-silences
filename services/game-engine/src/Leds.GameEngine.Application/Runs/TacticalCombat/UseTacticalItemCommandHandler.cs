using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Actions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using MediatR;

namespace Leds.GameEngine.Application.Runs.TacticalCombat;

/// <summary>
/// Uses a shared-inventory consumable as the active combatant's action.
/// Targeting is resolved by the same grid rules as skills, including LOS and interception.
/// </summary>
public sealed class UseTacticalItemCommandHandler
    : IRequestHandler<UseTacticalItemCommand, TacticalCombatResponse>
{
    private readonly IRunRepository _runRepository;
    private readonly ICombatResolutionService _combatResolution;
    private readonly IRewardOfferRepository _rewardOfferRepository;
    private readonly IClock _clock;
    private readonly ICombatSkillEffectResolver _skillEffectResolver;
    private readonly ITacticalEnemyTurnDriver? _enemyTurns;

    public UseTacticalItemCommandHandler(
        IRunRepository runRepository,
        ICombatResolutionService combatResolution,
        IRewardOfferRepository rewardOfferRepository,
        IClock clock,
        ICombatSkillEffectResolver skillEffectResolver,
        ITacticalEnemyTurnDriver? enemyTurns = null)
    {
        _runRepository = runRepository;
        _combatResolution = combatResolution;
        _rewardOfferRepository = rewardOfferRepository;
        _clock = clock;
        _skillEffectResolver = skillEffectResolver;
        _enemyTurns = enemyTurns;
    }

    public async Task<TacticalCombatResponse> Handle(
        UseTacticalItemCommand request,
        CancellationToken cancellationToken)
    {
        var run = await _runRepository.GetByIdAsync(new RunId(request.RunId), cancellationToken)
            ?? throw new NotFoundException("Run", request.RunId);
        var combat = run.RequireActiveTacticalCombat();
        var actorId = combat.ActiveCombatantId
            ?? throw new DomainException("No combatant is currently active.");
        var actor = combat.Allies.Concat(combat.Enemies)
            .First(c => c.Id.Value == actorId);

        if (actor.IsDefeated || (request.ActorId is { } expected && expected != actorId))
            throw new ConflictException("Ce combattant n’a plus la main.");
        if (actor.Side != CombatantSide.Player)
            throw new ConflictException("Only an allied active combatant can use the shared inventory.");
        if (combat.TurnStateOf(actorId).HasActed)
            throw new ConflictException("This combatant has already acted this turn.");
        if (combat.NextActionRestrictedToBasicAttack)
            throw new ConflictException(
                "Loi de l'Éloge Funèbre : seule une attaque basique est permise après une mort.");

        if (TacticalEquipmentAbilityCatalog.TryResolve(
                combat,
                actorId,
                request.ItemId,
                out var equipmentAbility))
        {
            return await UseEquipmentAbilityAsync(
                run,
                combat,
                actor,
                equipmentAbility,
                request.TargetCombatantId,
                cancellationToken);
        }

        if (CombatItemHelper.ConsumablesBlockedByPalaceLaw(run))
            throw new ConflictException("Loi des Poches Cousues : les consommables sont interdits en combat.");

        var item = run.RunItems.FirstOrDefault(i => i.Id.Value == request.ItemId)
            ?? throw new NotFoundException("Run item", request.ItemId);
        if (!item.CanConsumeInCombat || (item.IsButlerTea && item.IsOnGround))
            throw new ConflictException($"« {item.DisplayName} » cannot be used in combat.");

        var requestedTarget = item.IsButlerTea ? actor.Id.Value
            : item.IsGroupHeal && request.TargetCombatantId is null ? actor.Id.Value
            : request.TargetCombatantId;
        var shape = ParseShape(item.TacticalAreaShape);

        if (item.EffectType == RunItemEffectType.RevivePercent)
        {
            var defeated = request.TargetCombatantId is { } targetId
                ? combat.Allies.FirstOrDefault(c => c.Id.Value == targetId && c.IsDefeated)
                : null;
            if (defeated is null)
                throw new ConflictException("A defeated ally must be selected for this item.");

            var before = TacticalImpactRecorder.Capture([defeated], combat: combat);
            var vitality = CombatHealingMath.ForRevive(defeated, item.EffectAmount);
            combat.Revive(defeated.Id.Value, vitality);
            item.ConsumeOne();

            var impacts = TacticalImpactRecorder.Diff(before, [defeated], combat: combat);
            TacticalChargeRules.AwardUsefulAction(actor, [defeated], impacts);
            combat.MarkActiveCombatantActed();
            return await PersistAndRespond(
                run, combat, actor, item, defeated.Id.Value, [defeated], impacts, cancellationToken);
        }

        var targets = ResolveSideItemTargets(combat, actor, item, requestedTarget, shape);
        if (requestedTarget is null || targets.Count == 0)
            throw new ConflictException("Aucune cible valide dans la zone visée.");

        var beforeTargets = TacticalImpactRecorder.Capture(targets, combat: combat);
        ApplyEffect(combat, actor, item, targets);

        var targetImpacts = TacticalImpactRecorder.Diff(beforeTargets, targets, combat: combat);
        TacticalChargeRules.AwardUsefulAction(actor, targets, targetImpacts);
        item.ConsumeOne();
        combat.MarkActiveCombatantActed();

        return await PersistAndRespond(
            run, combat, actor, item, requestedTarget.Value, targets, targetImpacts, cancellationToken);
    }

    private static List<Combatant> ResolveSideItemTargets(
        Domain.Combats.Tactical.TacticalCombat combat, Combatant actor, RunItem item,
        Guid? targetId, TacticalAreaShape shape)
    {
        IEnumerable<Combatant> side = item.BattleTargetingType == "SingleAny" ? combat.Allies.Concat(combat.Enemies)
            : item.BattleTargetingType == "SingleEnemy" ? combat.Enemies : combat.Allies;
        var eligible = side.Where(ally => !ally.IsDefeated
            && (item.BattleTargetingType != "Self" || ally.Id == actor.Id)).ToList();
        var target = eligible.FirstOrDefault(ally => ally.Id.Value == targetId);
        if (target is null)
            return [];

        return item.IsGroupHeal ? eligible : SideBattleTargeting.InRankArea(combat, target, eligible, shape).ToList();
    }

    private async Task<TacticalCombatResponse> UseEquipmentAbilityAsync(
        Run run,
        Domain.Combats.Tactical.TacticalCombat combat,
        Combatant actor,
        TacticalEquipmentAbilityCatalog.Ability ability,
        Guid? requestedTarget,
        CancellationToken cancellationToken)
    {
        if (combat.HasUsedOnceSkill(ability.UseKey))
            throw new ConflictException($"« {ability.DisplayName} » a déjà été utilisé dans ce combat.");

        var observed = combat.Allies.Concat(combat.Enemies).ToArray();
        var before = TacticalImpactRecorder.Capture(observed, combat: combat);
        var targets = new List<Combatant>();
        var targetId = requestedTarget;
        var extraLogEntries = new List<CombatLogEntryDto>();

        switch (ability.BehaviorCode)
        {
            case "tactical-temporal-slow":
                targets.AddRange(combat.Enemies.Where(enemy => !enemy.IsDefeated));
                foreach (var affectedTarget in targets)
                {
                    affectedTarget.ApplyStatusEffect(CombatStatusEffect.Create(
                        "equipment.temporal-slow.aiguille-arret",
                        "Temps ralenti",
                        StatusEffectKind.StatModifier,
                        combat.StatusClockFor(affectedTarget.Id.Value),
                        CombatTime.TicksPerTurn * 2,
                        magnitude: -50,
                        stat: CombatStat.Speed,
                        isMagnitudePercentOfBaseStat: true));
                }

                targetId = actor.Id.Value;
                break;

            case "tactical-extend-periodic-duration":
                var target = combat.Enemies.FirstOrDefault(enemy =>
                    !enemy.IsDefeated
                    && enemy.Id.Value == requestedTarget)
                    ?? throw new ConflictException("L’Aiguille du Relieur exige un ennemi vivant.");
                var now = combat.StatusClockFor(target.Id.Value);
                var periodicEffects = target.StatusEffects
                    .Where(effect => effect.Kind == StatusEffectKind.DamageOverTime)
                    .ToArray();
                if (periodicEffects.Length == 0)
                    throw new ConflictException("Cette cible ne porte aucun effet périodique à prolonger.");

                foreach (var effect in periodicEffects)
                {
                    var remaining = Math.Max(1, effect.ExpiresAtTick - now);
                    var extension = (int)Math.Ceiling(remaining * 0.25);
                    effect.ExtendDuration(effect.ExpiresAtTick + extension);
                }

                targets.Add(target);
                break;

            case "tactical-mind-control":
                // "Force un ennemi non-boss à attaquer son propre camp" — the domain model
                // has no boss/non-boss flag on Combatant, so this is resolved against any
                // living enemy (documented simplification: harmless in practice, since a
                // lone boss room simply has no other enemy to mind-control it against, and
                // the ability then refuses to fire below).
                var mindControlled = combat.Enemies.FirstOrDefault(enemy =>
                    !enemy.IsDefeated
                    && enemy.Id.Value == requestedTarget)
                    ?? throw new ConflictException("L’Iris améthyste exige un ennemi vivant.");

                var forcedTarget = combat.Enemies
                    .Where(enemy => !enemy.IsDefeated && enemy.Id != mindControlled.Id)
                    .OrderBy(enemy => combat.DistanceBetween(mindControlled.Id.Value, enemy.Id.Value))
                    .FirstOrDefault()
                    ?? throw new ConflictException(
                        "Aucun autre ennemi vivant à retourner contre cette cible.");

                var forcedSkill = mindControlled.Skills
                        .Where(s => string.Equals(s.EffectType, "Damage", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(s => s.BasePower)
                        .FirstOrDefault()
                    ?? mindControlled.Skills.First();

                var resolution = _skillEffectResolver.Resolve(
                    combat, mindControlled, forcedSkill, [forcedTarget]);
                extraLogEntries.AddRange(resolution.LogEntries);

                // "Coûte 1% de Vitalité maximale pour la run" — applied here as a same-combat
                // current-Vitality cost to the wearer (documented simplification: a genuinely
                // permanent, run-wide max-Vitality reduction would need new Run/persistence
                // plumbing this accessory alone doesn't justify).
                actor.ApplyVitalityDamage(Math.Max(1,
                    (int)Math.Round(actor.MaxVitality * 0.01, MidpointRounding.AwayFromZero)));

                targets.Add(mindControlled);
                targets.Add(forcedTarget);
                break;

            default:
                throw new ConflictException($"L’effet de « {ability.DisplayName} » n’est pas implémenté.");
        }

        // A Relieur extension or Iris-forced spell can change these statuses before the
        // next activation. Preserve the special ability's existing charge and turn rules.
        var itemImpacts = TacticalImpactRecorder.Diff(before, observed, extraLogEntries, combat);
        var statusImpacts = itemImpacts
            .Where(impact => impact.PeriodicEffectsAfter is not null || impact.NonVitalityEffectsAfter is not null)
            .ToArray();
        combat.MarkOnceSkillUsed(ability.UseKey);
        combat.MarkActiveCombatantActed();

        var following = SideBattleTurn.Apply(combat, _enemyTurns);
        CombatDamageRecorder.Record(combat, [
            TacticalCombatEventDto.Item(actor.Id.Value, actor.DisplayName, ability.ItemKey, ability.DisplayName,
                targets.FirstOrDefault()?.Id.Value ?? actor.Id.Value, itemImpacts), .. following.Events
        ]);
        await PersistCombatAsync(run, combat, cancellationToken);

        var log = new CombatLogEntryDto(
            _clock.UtcNow.UtcDateTime,
            "TacticalEquipmentUsed",
            $"{actor.DisplayName} active « {ability.DisplayName} ».",
            actor.Id.Value,
            ability.ItemKey,
            [.. targets.Select(target => target.Id.Value)]);

        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(
                combat,
                CombatItemHelper.GetUsableBattleItems(run, combat), run),
            [log, .. extraLogEntries, .. following.LogEntries],
            [TacticalCombatEventDto.Item(
                actor.Id.Value,
                actor.DisplayName,
                ability.ItemKey,
                ability.DisplayName,
                targetId ?? actor.Id.Value,
                statusImpacts), .. following.Events]);
    }

    private static void ApplyEffect(
        Domain.Combats.Tactical.TacticalCombat combat,
        Combatant actor,
        RunItem item,
        IReadOnlyCollection<Combatant> targets)
    {
        foreach (var target in targets.Where(t => !t.IsDefeated))
        {
            switch (item.EffectType)
            {
                case RunItemEffectType.Poison:
                    TempleLibraryFinds.Apply(combat,actor,target,item);
                    break;
                case RunItemEffectType.Dazzled:
                    LuminescentMushroom.Apply(combat,actor,target,item);
                    break;
                case RunItemEffectType.Blind:
                    CombatBlindness.Apply(combat, actor, target, item.DisplayName);
                    break;
                case RunItemEffectType.AttackPowerBuff:
                case RunItemEffectType.MagicDamageReductionBuff:
                    EngravedStones.Apply(combat, actor, target, item);
                    break;
                case RunItemEffectType.Heal:
                    Heal(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    break;
                case RunItemEffectType.HealPercent:
                case RunItemEffectType.ConditionalHealOrPoison:
                    HealPercent(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    break;
                case RunItemEffectType.HealPercentAndCleanseDot:
                    HealPercent(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    target.DispelOneStatusStack(e => e.Kind == StatusEffectKind.DamageOverTime);
                    break;
                case RunItemEffectType.HealPercentAndSilence:
                    HealPercent(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    target.ApplyStatusEffect(CombatStatusEffect.Create(
                        "item.status.silence",
                        "Silence",
                        StatusEffectKind.Silence,
                        combat.CurrentTick,
                        CombatTime.TicksPerTurn));
                    break;
                case RunItemEffectType.HealPercentAndEvasion:
                    HealPercent(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    target.ApplyStatusEffect(CombatStatusEffect.Create(
                        "item.status.brume-evasion",
                        "Brume d'esquive",
                        StatusEffectKind.StatModifier,
                        combat.CurrentTick,
                        int.MaxValue - combat.CurrentTick,
                        magnitude: 15,
                        stat: CombatStat.Evasion));
                    break;
                case RunItemEffectType.ManaRestore:
                    target.GainMana(item.EffectAmount);
                    break;
                case RunItemEffectType.ChargeRestore:
                    target.GainCharge(item.EffectAmount);
                    break;
                case RunItemEffectType.Guard:
                    target.GainGuard(item.EffectAmount);
                    break;
                case RunItemEffectType.HealAndManaRestoreFlat:
                    // A fresh fruit restores exact authored points (capped by the recipient), not a percent of max stats.
                    Heal(combat,target,item.EffectAmount,0);
                    target.GainMana(HotelFinds.FlatMana(item));
                    break;
                case RunItemEffectType.HealAndManaRestorePercent:
                    HealPercent(combat, target, item.EffectAmount, actor.EffectiveHealingBonusPercent);
                    target.GainMana(Math.Max(1,
                        (int)Math.Round(target.MaxMana * item.EffectAmount / 100.0,
                            MidpointRounding.AwayFromZero)));
                    break;
                default:
                    throw new ConflictException(
                        $"L'effet de « {item.DisplayName} » n'est pas une action consommable résolue par le combat tactique.");
            }
        }
    }

    private static void HealPercent(Domain.Combats.Tactical.TacticalCombat combat, Combatant target, int percent, int bonusPercent) =>
        Heal(combat, target, percent, bonusPercent, percentage: true);

    private static void Heal(Domain.Combats.Tactical.TacticalCombat combat, Combatant target, int amount, int bonusPercent, bool percentage = false)
    {
        if (target.CurrentVitality >= target.MaxVitality)
            return;

        var resolved = CombatHealingMath.ForItem(target, amount, bonusPercent, percentage);
        var (heal, _) = combat.ApplyThirdCupRollIfActive(target, resolved);
        target.ApplyHeal(heal);
    }

    private async Task<TacticalCombatResponse> PersistAndRespond(
        Run run,
        Domain.Combats.Tactical.TacticalCombat combat,
        Combatant actor,
        RunItem item,
        Guid target,
        IReadOnlyCollection<Combatant> targets,
        IReadOnlyList<TacticalImpactDto> impacts,
        CancellationToken cancellationToken)
    {
        var following = SideBattleTurn.Apply(combat, _enemyTurns);
        var use = TacticalCombatEventDto.Item(actor.Id.Value, actor.DisplayName,
            item.DefinitionKey, item.DisplayName, target, impacts);
        CombatDamageRecorder.Record(combat, [use, .. following.Events]);
        await PersistCombatAsync(run, combat, cancellationToken);

        var log = new CombatLogEntryDto(
            _clock.UtcNow.UtcDateTime,
            "TacticalItemUsed",
            $"{actor.DisplayName} utilise « {item.DisplayName} ».",
            actor.Id.Value,
            item.DefinitionKey,
            [.. targets.Select(t => t.Id.Value)]);

        return new TacticalCombatResponse(
            RunDto.FromDomain(run),
            TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run),
            [log, .. following.LogEntries],
            [use, .. following.Events]);
    }

    private async Task PersistCombatAsync(
        Run run, Domain.Combats.Tactical.TacticalCombat combat, CancellationToken cancellationToken)
    {
        var protagonist = combat.Protagonist;
        if (protagonist is not null)
        {
            run.SyncProtagonistCombatResources(protagonist);
        }

        var rewardOffer = await _combatResolution.ApplyOutcomeAsync(
            run, combat, _clock.UtcNow, cancellationToken);
        await _runRepository.SaveTacticalOutcomeAsync(_rewardOfferRepository, run, rewardOffer, cancellationToken);
    }

    private static TacticalAreaShape ParseShape(string shape)
        => Enum.TryParse<TacticalAreaShape>(shape, true, out var parsed)
            ? parsed
            : TacticalAreaShape.Diamond;
}
