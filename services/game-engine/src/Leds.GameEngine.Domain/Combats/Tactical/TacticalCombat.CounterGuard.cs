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
    LastOath = 1 << 16,
    MobileGuard = 1 << 17,
    LastBreath = 1 << 18,
    RallyRiposte = 1 << 19,
    BranchMastery = 1 << 20,
    TamedFrenzy = 1 << 21,
    SecondWind = 1 << 22,
    BulwarkWave = 1 << 23,
    KeptOath = 1 << 24,
    UnyieldingLine = 1 << 25,
}

public sealed partial class TacticalCombat
{
    public const string CounterGuardSkillKey = "skill.porteur.counter-guard";
    public const string CounterGuardRiposteKey = "skill.porteur.counter-guard.riposte";
    public const string CounterGuardElanEffectKey = "talent.porteur.formation-elan";
    public const string CounterGuardElanName = "Déplacement défensif";
    public const string CounterGuardResolveEffectKey = "porteur.counter-guard.resolve";
    public const string CounterGuardResolveName = "Élan de garde";
    private const int CounterGuardResolvePerCharge = 5;
    public const string CounterGuardName = "Contre-garde";
    public const string CounterGuardRiposteName = "Riposte";

    public Guid? CounterGuardProtectorId { get; private set; }
    // The old single-ally marker remains readable on the wire and in persistence.
    public Guid? CounterGuardProtectedId => null;
    public CounterGuardTalents CounterGuardUpgrades { get; private init; }
    private readonly List<CounterGuardDelayedWindow> _counterGuardDelayedWindows = [];
    private bool _counterGuardInterceptionPending;
    public IReadOnlyList<CounterGuardDelayedWindow> CounterGuardDelayedWindows => _counterGuardDelayedWindows.AsReadOnly();
    // A window belongs to the Porteur (ProtectedId is the existing wire field).
    // FirstEligibleTick prevents a second reaction inside the same activation.
    // TriggerRound is the upper bound for presentation; expiry is tied to the owner's activation.
    public sealed record CounterGuardDelayedWindow(Guid ProtectedId, int TriggerRound, int FirstEligibleTick = 0);
    public sealed record CounterGuardRankChange(Guid CombatantId, SideBattleRank Previous, SideBattleRank Rank);
    public sealed record CounterGuardReaction(Combatant Protector, bool Focused, CounterGuardRankChange? Position,
        bool DamageCancelled = false, bool Heroic = false);

    private void ClearCounterGuard()
    {
        CounterGuardPorteur?.RemoveStatusEffect(LastOathArmedEffectKey);
        CounterGuardProtectorId = null;
    }

    /// <summary>Multiplier for incoming combat damage before Guard, including periodic damage.</summary>
    public decimal CounterGuardDamageMultiplier(Combatant defender, bool intercepting = false)
    {
        if (defender.IsDefeated)
            return 1m;

        var multiplier = IsRearProtected(defender) ? .90m : 1m;
        if (defender.HasLastBastion)
            multiplier *= 1m - Combatant.LastBastionDamageReductionPercent / 100m;
        if (HasFrenzy(defender))
            multiplier *= IsFrenzyTamed(defender, intercepting) ? 1.05m : 1.125m;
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
        IsPositionallyRearProtected(defender);

    private bool IsPositionallyRearProtected(Combatant defender) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.RearProtection) && IsBehindPorteur(defender);

    private bool IsBehindPorteur(Combatant defender) =>
        Status == CombatStatus.Active && !defender.IsDefeated && _allies.Contains(defender)
        && CounterGuardPorteur is { IsDefeated: false } porteur && defender != porteur
        && RankOf(defender) > RankOf(porteur);

    public Combatant? SharedProtectionFor(Combatant actor, Combatant defender, CombatantSkill skill) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.SharedProtection) && _enemies.Contains(actor)
        && string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        && IsBehindPorteur(defender) ? CounterGuardPorteur : null;

    /// <summary>Consumes Seconde ouverture on eligible damage validated by the direct-hit resolver.</summary>
    public Combatant? TryConsumeDelayedCounterGuard(Guid damagedAllyId, IEnumerable<Guid> possibleAttackerIds)
    {
        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.DelayedRiposte) || Status != CombatStatus.Active
            || CounterGuardPorteur is not { CanPerformRiposte: true } porteur || porteur.Id.Value == damagedAllyId
            || !_allies.Any(ally => ally.Id.Value == damagedAllyId)
            || _counterGuardDelayedWindows.Count == 0
            || CurrentTick < _counterGuardDelayedWindows[0].FirstEligibleTick)
            return null;

        var attacker = possibleAttackerIds
            .Select(sourceId => _enemies.FirstOrDefault(enemy => enemy.Id.Value == sourceId && !enemy.IsDefeated))
            .FirstOrDefault(enemy => enemy is not null);
        if (attacker is not null)
            _counterGuardDelayedWindows.Clear();
        return attacker;
    }

    /// <summary>Settles the interception after damage and the immediate riposte, if any.</summary>
    public int? CompleteCounterGuardInterception(bool riposted)
    {
        if (!_counterGuardInterceptionPending)
            return null;

        _counterGuardInterceptionPending = false;
        if (riposted || CounterGuardPorteur is not { IsDefeated: false } porteur)
            return null;

        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.DelayedRiposte))
        {
            GrantCounterGuardResolve(porteur);
            return null;
        }

        var expiryRound = RoundNumber + 1;
        _counterGuardDelayedWindows.Clear();
        _counterGuardDelayedWindows.Add(new(porteur.Id.Value, expiryRound, CurrentTick + 1));
        return expiryRound;
    }

    private static int CounterGuardResolvePercent(Combatant actor) =>
        actor.StatusEffects.FirstOrDefault(effect => effect.Key == CounterGuardResolveEffectKey)?.Magnitude ?? 0;

    private void GrantCounterGuardResolve(Combatant porteur, int gained = CounterGuardResolvePerCharge)
    {
        porteur.ReplaceStatusEffect(CombatStatusEffect.Create(
            CounterGuardResolveEffectKey, CounterGuardResolveName, StatusEffectKind.StatModifier,
            StatusClockFor(porteur.Id.Value), durationTicks: 0,
            magnitude: CounterGuardResolvePercent(porteur) + gained, stat: CombatStat.None,
            isPermanent: true, sourceCombatantId: porteur.Id.Value, sourceActionName: CounterGuardName,
            sourceCasterName: porteur.DisplayName));
    }

    public decimal CounterGuardResolveMultiplier(Combatant actor) =>
        actor == CounterGuardPorteur && !actor.IsDefeated ? 1m + CounterGuardResolvePercent(actor) / 100m : 1m;

    public void ConsumeCounterGuardResolve(Combatant actor)
    {
        if (actor == CounterGuardPorteur)
            actor.RemoveStatusEffect(CounterGuardResolveEffectKey);
    }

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

    private CounterGuardRankChange? ChangeFormationRank(Combatant combatant, SideBattleRank rank, bool voluntary = false)
    {
        var id = combatant.Id.Value;
        var origin = PositionOf(id);
        if (rank == origin.Rank || (rank != SideBattleRank.Back && ButlerIsRankLocked(combatant))) return null;
        if (!voluntary && TryBlockForcedRankChange(combatant))
            return null;
        _positions[id] = origin with { Rank = rank };
        if (origin.Rank == SideBattleRank.Front && IsTrainingBoss(combatant))
            ResetTrainingBossOpening(combatant);
        ApplyCounterGuardElan(combatant);
        ApplyVigilantFormation(combatant);
        if (ActiveInterception?.ProtectorId == id && rank >= PositionOf(ActiveInterception.ProtectedId).Rank)
            ActiveInterception = null;
        return new(id, origin.Rank, rank);
    }

    public CounterGuardRankChange? CompleteCounterGuardInterposition(Combatant ally) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.Interposition)
        && CounterGuardPorteur is { IsDefeated: false } porteur
            ? ChangeFormationRank(porteur, RankOf(ally), voluntary: true)
            : null;

    public CounterGuardRankChange? CompleteCounterGuardRetreat(Combatant ally) =>
        CounterGuardUpgrades.HasFlag(CounterGuardTalents.Retreat) && _allies.Contains(ally)
        && !ally.IsDefeated && RankOf(ally) < SideBattleRank.Back
            ? ChangeFormationRank(ally, RankOf(ally) + 1)
            : null;

    private const CounterGuardTalents ClassicPorteurTalents =
        CounterGuardTalents.Interposition | CounterGuardTalents.Elan | CounterGuardTalents.LeapingStrike
        | CounterGuardTalents.VigilantLeap | CounterGuardTalents.RankWideLeap
        | CounterGuardTalents.Designation | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte
        | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.Flurry
        | CounterGuardTalents.Retreat | CounterGuardTalents.RearProtection | CounterGuardTalents.SharedProtection
        | CounterGuardTalents.SteadfastGuard | CounterGuardTalents.LastBastion;

    public CombatTalentProgression PorteurTalentProgression
    {
        get
        {
            const int size = 5;
            var rank = Math.Min(size, BitOperations.PopCount((uint)(CounterGuardUpgrades & ClassicPorteurTalents))+PorteurFireTalents.Points(CounterGuardPorteur)+PorteurEarthTalents.Points(CounterGuardPorteur)+PorteurWindTalents.Points(CounterGuardPorteur));
            var final = rank == size && CounterGuardUpgrades.HasFlag(CounterGuardTalents.Frenzy);
            return new(size, rank, final, final ? HeroicPoints : 0);
        }
    }

    /// <summary>The playable Porteur, not just any ally with a guard role or similar name.</summary>
    public Combatant? CounterGuardPorteur => Protagonist is { } protagonist &&
        (string.Equals(protagonist.SourceKey, "character.player.self", StringComparison.OrdinalIgnoreCase)
         || string.Equals(protagonist.SourceKey, "player.self", StringComparison.OrdinalIgnoreCase))
        ? protagonist : null;

    // Older builds and explicit legacy talent trials retain their guard reactions until their redesign.
    public bool HasCounterGuardTechnique => CounterGuardPorteur is { } porteur &&
        (CounterGuardUpgrades != CounterGuardTalents.None || porteur.PermanentSkills.All(s => s.Key != PorteurInnate.Key));

    public string? CounterGuardUnavailableReason(Guid actorId)
    {
        if (!HasCounterGuardTechnique)
            return "Contre-garde n’est plus le talent inné du Porteur.";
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

    public Combatant ArmCounterGuard(Guid actorId, Guid? protectedId = null, SideBattleRank? destination = null)
    {
        if (CounterGuardUnavailableReason(actorId) is { } reason)
            throw new DomainException(reason);

        if (protectedId.HasValue)
            throw new DomainException("Contre-garde protège le groupe et ne cible plus un allié.");

        var porteur = CounterGuardPorteur!;
        if (destination.HasValue && !CounterGuardUpgrades.HasFlag(CounterGuardTalents.MobileGuard))
            throw new DomainException("Changer de rang avec Contre-garde requiert Garde mobile.");
        if (destination is { } rank && rank != RankOf(porteur))
            MoveActiveCombatantToRank(rank);
        else
            MarkActiveCombatantActed();
        CounterGuardProtectorId = actorId;
        return porteur;
    }

    public const string CounterGuardSweepTag = "counterguard:split-sweep";

    /// <summary>The authored mannequin sweep can lose one hit without losing the rest of its area.</summary>
    public static bool CanCounterGuardSplitSweep(CombatantSkill skill) =>
        skill.TacticalAreaShape == TacticalAreaShape.Cross && IsCounterGuardPhysical(skill) && IsCounterGuardMelee(skill)
        && skill.Tags.Contains(CounterGuardSweepTag, StringComparer.OrdinalIgnoreCase);

    public static bool CanCounterGuardInterceptStrike(CombatantSkill skill, int targetCount) =>
        IsCounterGuardInterceptable(skill) && (targetCount == 1 || CanCounterGuardSplitSweep(skill));

    /// <summary>Area eligibility is authored, not inferred from the number of survivors on a rank.</summary>
    public static bool IsCounterGuardInterceptable(CombatantSkill skill) =>
        (IsCounterGuardPhysical(skill) || string.Equals(skill.Category, "Magic", StringComparison.OrdinalIgnoreCase))
        && skill.TargetingType is "SingleEnemy" or "AllyOrEnemy"
        && (skill.TacticalAreaShape == TacticalAreaShape.Single || CanCounterGuardSplitSweep(skill));

    private static bool IsCounterGuardPhysical(CombatantSkill skill) =>
        string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase);

    public static bool IsCounterGuardPhysicalMelee(CombatantSkill skill) =>
        IsCounterGuardPhysical(skill) && IsCounterGuardMelee(skill);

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
            || protectorId == intendedTarget.Id.Value || !IsCounterGuardInterceptable(skill)
            || CounterGuardPorteur is not { IsDefeated: false } protector || protector.Id.Value != protectorId)
            return null;

        var heroic = HasArmedLastOath(protector);
        if (heroic && (!HasFrenzy(protector) || !IsCounterGuardPhysical(skill)
            || skill.TacticalAreaShape != TacticalAreaShape.Single))
            return null;

        ClearCounterGuard();
        _counterGuardInterceptionPending = true;
        return new(protector, CounterGuardUpgrades.HasFlag(CounterGuardTalents.Designation), null,
            DamageCancelled: IsCounterGuardPhysical(skill) && HasFrenzy(protector), Heroic: heroic);
    }
}
