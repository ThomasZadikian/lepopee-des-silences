using System.Numerics;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

[Flags]
public enum CounterGuardTalents
{
    None = 0,
    Interposition = 1,
    Designation = 2,
    Retreat = 4,
    Elan = 8,
    DelayedRiposte = 16,
    RearProtection = 32,
    LeapingStrike = 64,
    DoubleRiposte = 128,
    SharedProtection = 256,
    VigilantLeap = 512,
    CollectiveRearProtection = 1024,
    SteadfastGuard = 2048,
    RankWideLeap = 4096,
    Flurry = 8192,
    LastBastion = 16384,
    Frenzy = 32768,
}

public sealed partial class TacticalCombat
{
    public const string CounterGuardSkillKey = "skill.porteur.counter-guard";
    public const string CounterGuardRiposteKey = "skill.porteur.counter-guard.riposte";
    public const string CounterGuardElanEffectKey = "talent.porteur.formation-elan";
    public const string CounterGuardElanName = "Déplacement défensif";
    public const string CounterGuardName = "Contre-garde";
    public const string CounterGuardRiposteName = "Riposte";

    public Guid? CounterGuardProtectorId { get; private set; }
    public Guid? CounterGuardProtectedId { get; private set; }
    public CounterGuardTalents CounterGuardUpgrades { get; private init; }
    private readonly List<CounterGuardDelayedWindow> _counterGuardDelayedWindows = [];
    private readonly HashSet<ActivationTicks> _emittedCounterGuardTickRipostes = new(ReferenceEqualityComparer.Instance);
    public IReadOnlyList<CounterGuardDelayedWindow> CounterGuardDelayedWindows => _counterGuardDelayedWindows.AsReadOnly();
    // The trigger opens at FirstEligibleTick. TriggerRound is the last eligible round.
    public sealed record CounterGuardDelayedWindow(Guid ProtectedId, int TriggerRound, int FirstEligibleTick = 0);
    public sealed record CounterGuardRankChange(Guid CombatantId, SideBattleRank Previous, SideBattleRank Rank);
    public sealed record CounterGuardReaction(Combatant Protector, bool Focused, CounterGuardRankChange? Position,
        int? DelayedRiposteTriggerRound = null, bool DamageCancelled = false);

    private void ClearCounterGuard()
    {
        CounterGuardProtectorId = null;
        CounterGuardProtectedId = null;
    }

    /// <summary>Multiplier for incoming combat damage before Guard, including periodic damage.</summary>
    public decimal CounterGuardDamageMultiplier(Combatant defender)
    {
        if (defender.IsDefeated)
            return 1m;

        var multiplier = IsRearProtected(defender) ? .90m : 1m;
        if (defender.HasLastBastion)
            multiplier *= 1m - Combatant.LastBastionDamageReductionPercent / 100m;
        if (HasFrenzy(defender))
            multiplier *= 1.125m;
        if (CounterGuardPorteur == defender)
        {
            if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.Elan)
                && defender.StatusEffects.Any(effect => effect.Key == CounterGuardElanEffectKey))
                multiplier *= .95m;
            if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.SteadfastGuard)
                && defender.StatusEffects.FirstOrDefault(effect => effect.Key == SteadfastGuardKey) is { } shield)
                multiplier *= 1m - shield.Magnitude / 100m;
        }
        return multiplier * (1m + (defender.TrainingBossEffectMagnitude(TrainingBossTerror)
            + defender.TrainingBossEffectMagnitude(TrainingBossWeakness)) / 100m);
    }

    public bool IsRearProtected(Combatant defender) =>
        IsPositionallyRearProtected(defender) || HasCollectiveRearProtection(defender);

    private bool IsPositionallyRearProtected(Combatant defender) =>
        Status == CombatStatus.Active && !defender.IsDefeated
        && CounterGuardUpgrades.HasFlag(CounterGuardTalents.RearProtection) && _allies.Contains(defender)
        && CounterGuardPorteur is { IsDefeated: false } porteur && defender != porteur
        && RankOf(defender) > RankOf(porteur);

    public Combatant? SharedProtectionFor(Combatant actor, Combatant defender, CombatantSkill skill) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.SharedProtection) && _enemies.Contains(actor)
        && string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        && IsPositionallyRearProtected(defender) ? CounterGuardPorteur : null;

    /// <summary>Consumes the matching window after hostile damage to vitality or guard, unless the Porteur is blocked.</summary>
    public Combatant? TryConsumeDelayedCounterGuard(Guid damagedAllyId, IEnumerable<Guid> possibleAttackerIds)
    {
        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.DelayedRiposte) || Status != CombatStatus.Active
            || CounterGuardPorteur is not { CanPerformRiposte: true } porteur || porteur.Id.Value == damagedAllyId)
            return null;

        var index = _counterGuardDelayedWindows.FindIndex(window =>
            window.ProtectedId == damagedAllyId && RoundNumber <= window.TriggerRound && CurrentTick >= window.FirstEligibleTick);
        if (index < 0)
            return null;

        foreach (var sourceId in possibleAttackerIds)
        {
            if (_enemies.FirstOrDefault(enemy => enemy.Id.Value == sourceId && !enemy.IsDefeated) is not { } attacker)
                continue;
            _counterGuardDelayedWindows.RemoveAt(index);
            return attacker;
        }
        return null;
    }

    /// <summary>A periodic trigger formed during activation must only be executed once.</summary>
    public Guid? TakeActivationDelayedRiposte(ActivationTicks activation) =>
        activation.DelayedRiposteEnemyId is { } enemyId
        && _activationStatusTicks.Any(queued => ReferenceEquals(queued, activation))
        && _emittedCounterGuardTickRipostes.Add(activation)
            ? enemyId : null;

    private void ApplyCounterGuardElan(Combatant combatant)
    {
        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.Elan)
            || combatant != CounterGuardPorteur || combatant.IsDefeated)
            return;

        // The extra tick keeps the modifier active for the whole following
        // activation. AdvanceActivation removes it as that activation ends.
        combatant.ReplaceStatusEffect(CombatStatusEffect.Create(
            CounterGuardElanEffectKey, CounterGuardElanName, StatusEffectKind.StatModifier,
            StatusClockFor(combatant.Id.Value), CombatTime.TicksPerTurn + 1,
            magnitude: 10, stat: CombatStat.Speed, isMagnitudePercentOfBaseStat: true,
            sourceCombatantId: combatant.Id.Value, sourceActionName: CounterGuardElanName,
            sourceCasterName: combatant.DisplayName));
    }

    private void ExpireCounterGuardElan(Combatant combatant)
    {
        var elan = combatant.StatusEffects.FirstOrDefault(effect => effect.Key == CounterGuardElanEffectKey);
        if (elan is not null && StatusClockFor(combatant.Id.Value) >= elan.ExpiresAtTick - 1)
            combatant.RemoveStatusEffect(CounterGuardElanEffectKey);
    }

    private CounterGuardRankChange? ChangeFormationRank(Combatant combatant, SideBattleRank rank)
    {
        var id = combatant.Id.Value;
        var origin = PositionOf(id);
        if (rank == origin.Rank || (rank != SideBattleRank.Back && ButlerIsRankLocked(combatant))) return null;
        _positions[id] = origin with { Rank = rank };
        if (origin.Rank == SideBattleRank.Front && IsTrainingBoss(combatant))
            ResetTrainingBossOpening(combatant);
        ApplyCounterGuardElan(combatant);
        if (ActiveInterception?.ProtectorId == id && rank >= PositionOf(ActiveInterception.ProtectedId).Rank)
            ActiveInterception = null;
        return new(id, origin.Rank, rank);
    }

    public CounterGuardRankChange? CompleteCounterGuardRetreat(Combatant ally) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.Retreat) && _allies.Contains(ally)
        && !ally.IsDefeated && RankOf(ally) < SideBattleRank.Back
            ? ChangeFormationRank(ally, RankOf(ally) + 1)
            : null;

    private static readonly CounterGuardTalents[] PorteurBranches =
    [
        CounterGuardTalents.Interposition | CounterGuardTalents.Elan | CounterGuardTalents.LeapingStrike
            | CounterGuardTalents.VigilantLeap | CounterGuardTalents.RankWideLeap,
        CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte
            | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.Flurry,
        CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection | CounterGuardTalents.SharedProtection
            | CounterGuardTalents.SteadfastGuard | CounterGuardTalents.LastBastion,
    ];

    public CombatTalentProgression PorteurTalentProgression
    {
        get
        {
            const int size = 5;
            var rank = PorteurBranches.Max(branch => BitOperations.PopCount((uint)(CounterGuardUpgrades & branch)));
            return new(size, rank, rank == size && CounterGuardUpgrades.HasFlag(CounterGuardTalents.Frenzy));
        }
    }

    /// <summary>The playable Porteur, not just any ally with a guard role or similar name.</summary>
    public Combatant? CounterGuardPorteur => Protagonist is { } protagonist &&
        (string.Equals(protagonist.SourceKey, "character.player.self", StringComparison.OrdinalIgnoreCase)
         || string.Equals(protagonist.SourceKey, "player.self", StringComparison.OrdinalIgnoreCase))
        ? protagonist : null;

    public string? CounterGuardUnavailableReason(Guid actorId)
    {
        if (CounterGuardPorteur is not { IsDefeated: false } porteur || porteur.Id.Value != actorId)
            return "Seul le Porteur en vie peut utiliser Contre-garde.";
        if (Status != CombatStatus.Active || ActiveCombatantId != actorId || TurnStateOf(actorId).HasActed)
            return "Le Porteur n’a pas la main.";
        if (NextActionRestrictedToBasicAttack)
            return "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible.";
        if (string.Equals(ForgottenSkillKey, CounterGuardSkillKey, StringComparison.OrdinalIgnoreCase))
            return "Loi de l’Oubli Partiel : compétence oubliée pour cet étage.";
        return _allies.Any(ally => ally.Id.Value != actorId && !ally.IsDefeated)
            ? null : "Aucun autre allié en vie à protéger.";
    }

    public Combatant ArmCounterGuard(Guid actorId, Guid? protectedId = null)
    {
        if (CounterGuardUnavailableReason(actorId) is { } reason)
            throw new DomainException(reason);

        var requiresAlly = CounterGuardUpgrades.HasFlag(CounterGuardTalents.Designation);
        if (requiresAlly && !protectedId.HasValue)
            throw new DomainException("Choisis un allié à protéger avec Contre-garde.");
        if (protectedId is { } target && (!requiresAlly
            || !_allies.Any(ally => ally.Id.Value == target && target != actorId && !ally.IsDefeated)))
            throw new DomainException("Contre-garde ciblée requiert le talent Garde désignée et un autre allié en vie.");

        var porteur = CounterGuardPorteur!;
        MarkActiveCombatantActed();
        CounterGuardProtectorId = actorId;
        CounterGuardProtectedId = protectedId;
        return porteur;
    }

    public const string CounterGuardSweepTag = "counterguard:split-sweep";

    /// <summary>The authored mannequin sweep can lose one hit without losing the rest of its area.</summary>
    public static bool CanCounterGuardSplitSweep(CombatantSkill skill) =>
        skill.TacticalAreaShape == TacticalAreaShape.Cross && IsCounterGuardMelee(skill)
        && skill.Tags.Contains(CounterGuardSweepTag, StringComparer.OrdinalIgnoreCase);

    public static bool CanCounterGuardInterceptStrike(CombatantSkill skill, int targetCount) =>
        IsCounterGuardInterceptable(skill) && (targetCount == 1 || CanCounterGuardSplitSweep(skill));

    /// <summary>Area eligibility is authored, not inferred from the number of survivors on a rank.</summary>
    public static bool IsCounterGuardInterceptable(CombatantSkill skill) =>
        string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        && string.Equals(skill.TargetingType, "SingleEnemy", StringComparison.Ordinal)
        && (skill.TacticalAreaShape == TacticalAreaShape.Single || CanCounterGuardSplitSweep(skill));

    /// <summary>Use the authored attack mode or range, never the combatants' actual ranks.</summary>
    public static bool IsCounterGuardMelee(CombatantSkill skill) =>
        !skill.Tags.Contains("ranged", StringComparer.OrdinalIgnoreCase)
        && (skill.Tags.Contains("melee", StringComparer.OrdinalIgnoreCase) || skill.TacticalRange <= 1);

    /// <summary>Only the direct-hit resolver may consume this stance, after a confirmed hit roll.</summary>
    public CounterGuardReaction? TryInterceptCounterGuardHit(Combatant actor, Combatant intendedTarget, CombatantSkill skill)
    {
        if (Status != CombatStatus.Active || CounterGuardProtectorId is not { } protectorId
            || !_enemies.Contains(actor) || actor.IsDefeated
            || !_allies.Contains(intendedTarget) || intendedTarget.IsDefeated
            || CounterGuardProtectedId is { } selected && selected != intendedTarget.Id.Value
            || protectorId == intendedTarget.Id.Value || !IsCounterGuardInterceptable(skill)
            || CounterGuardPorteur is not { IsDefeated: false } protector || protector.Id.Value != protectorId)
            return null;

        var focused = CounterGuardProtectedId.HasValue;
        ClearCounterGuard();
        int? expiryRound = null;
        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.DelayedRiposte))
        {
            expiryRound = RoundNumber + 1;
            var targetId = intendedTarget.Id.Value;
            var firstEligibleTick = CurrentTick + 1;
            if (_counterGuardDelayedWindows.FirstOrDefault(window => window.ProtectedId == targetId) is { } existing)
                firstEligibleTick = Math.Min(existing.FirstEligibleTick, firstEligibleTick);
            _counterGuardDelayedWindows.RemoveAll(window => window.ProtectedId == targetId);
            _counterGuardDelayedWindows.Add(new(targetId, expiryRound.Value, firstEligibleTick));
        }
        var position = CounterGuardUpgrades.HasFlag(CounterGuardTalents.Interposition)
            ? ChangeFormationRank(protector, RankOf(intendedTarget)) : null;
        return new(protector, focused, position, expiryRound, DamageCancelled: HasFrenzy(protector));
    }
}
