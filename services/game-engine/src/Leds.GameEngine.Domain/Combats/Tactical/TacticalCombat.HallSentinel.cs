using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string SentinelSourceKey = "canon.enemy.sentinelle-seuil";
    public const string SentinelBastion = "Bastion";
    public const string SentinelSommation = "Sommation";
    public const string SentinelVerdict = "Verdict";
    public const string SentinelSealKey = "skill.hall.sentinel.seal";
    public const string SentinelGateKey = "skill.hall.sentinel.gate";
    public const string SentinelAssiseKey = "skill.hall.sentinel.assise";
    public const string SentinelWaveKey = "skill.hall.sentinel.wave";
    public const string SentinelLintelKey = "skill.hall.sentinel.lintel";
    public const string SentinelSealImpactKey = "skill.hall.sentinel.seal.release";
    public const string SentinelGateImpactKey = "skill.hall.sentinel.gate.release";
    public const string SentinelPendingKey = "hall.sentinel.seal.pending";
    private const string SentinelBrokenKey = "hall.sentinel.bastion.broken";
    private const string SentinelDiscountKey = "hall.sentinel.verdict.discount";
    private const string SentinelPressureKey = "hall.sentinel.sommation.pressure";
    private const string SentinelDamageScoreKey = "hall.sentinel.damage.score";

    public sealed record SentinelSealPreview(Guid CasterId, IReadOnlyList<SideBattleRank> Ranks, SideBattleRank? SafeRank);
    public sealed record SentinelSealRelease(IReadOnlyList<SideBattleRank> Ranks, bool IsGate, bool Weakened);

    public static bool IsHallSentinel(Combatant actor) => actor.Side == CombatantSide.Enemy
        && actor.EnemyTalents is not null && actor.SourceDefinitionKey == SentinelSourceKey;

    public static bool HasSentinelTalent(Combatant actor, string branch, int rank) =>
        IsHallSentinel(actor) && actor.EnemyTalents is { } tree && tree.BranchName == branch && tree.BranchRank >= rank;

    public static bool IsSentinelActionCooldown(string key) =>
        key is SentinelSealKey or SentinelGateKey or SentinelAssiseKey or SentinelWaveKey or SentinelLintelKey;

    private static CombatStatusEffect? SentinelMarker(Combatant actor, string key) =>
        actor.StatusEffects.FirstOrDefault(effect => string.Equals(effect.Key, key, StringComparison.Ordinal));

    public static bool IsInternalSentinelMarker(string key) =>
        key == SentinelDamageScoreKey || key == SentinelBrokenKey
        || key.StartsWith("hall.sentinel.safe.", StringComparison.Ordinal);

    public static int SentinelDamageScore(Combatant actor) => SentinelMarker(actor, SentinelDamageScoreKey)?.Magnitude ?? 0;
    public static int SentinelSealManaCost(Combatant actor) => SentinelMarker(actor, SentinelDiscountKey) is null ? 12 : 6;

    public void RecordSentinelDamage(Combatant actor, int actualDamage)
    {
        if (actor.Side == CombatantSide.Player && actualDamage > 0
            && Enemies.Any(enemy => !enemy.IsDefeated && HasSentinelTalent(enemy, SentinelVerdict, 1)))
            SetSentinelMarker(actor, SentinelDamageScoreKey, "Dégâts cumulés", SentinelDamageScore(actor) + actualDamage);
    }

    private void SetSentinelMarker(Combatant actor, string key, string name, int magnitude, int? activations = null)
    {
        var duration = activations is { } turns ? CombatTime.TicksPerTurn * (turns + 1) : 1;
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(key, name, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), duration, magnitude, isPermanent: activations is null));
    }

    private static string SentinelSafeKey(Combatant sentinel) => $"hall.sentinel.safe.{sentinel.Id.Value:N}";
    private static string SentinelLintelMark(Combatant sentinel) => $"hall.sentinel.lintel.{sentinel.Id.Value:N}";

    private static SideBattleRank[] DecodeSentinelRanks(int mask) =>
        [.. Enum.GetValues<SideBattleRank>().Where(rank => (mask & (1 << (int)rank)) != 0)];

    public IReadOnlyList<SentinelSealPreview> ActiveSentinelSeals => Enemies
        .Where(actor => !actor.IsDefeated && IsHallSentinel(actor))
        .Select(actor => (Actor: actor, Pending: SentinelMarker(actor, SentinelPendingKey)))
        .Where(value => value.Pending is not null)
        .Select(value =>
        {
            var ranks = DecodeSentinelRanks(value.Pending!.Magnitude);
            return new SentinelSealPreview(value.Actor.Id.Value, ranks, SentinelSafeRank(value.Actor, ranks));
        }).ToArray();

    private static SideBattleRank? SentinelSafeRank(Combatant actor, IReadOnlyList<SideBattleRank> ranks) =>
        ranks.Count switch
        {
            2 => Enum.GetValues<SideBattleRank>().First(rank => !ranks.Contains(rank)),
            1 when HasSentinelTalent(actor, SentinelSommation, 2) =>
                ranks[0] == SideBattleRank.Back ? SideBattleRank.Middle : ranks[0] + 1,
            _ => null
        };

    public static string SentinelRankName(SideBattleRank rank) => rank switch
    {
        SideBattleRank.Front => "Avant",
        SideBattleRank.Middle => "Milieu",
        _ => "Arrière"
    };

    public bool CanPrepareSentinelSeal(Combatant actor) => IsHallSentinel(actor) && !actor.IsDefeated
        && SentinelMarker(actor, SentinelPendingKey) is null;

    public SentinelSealPreview PrepareSentinelSeal(Combatant actor, SideBattleRank primary, bool gate)
    {
        if (!Enum.IsDefined(primary) || !CanPrepareSentinelSeal(actor) || (gate && actor.EnemyTalents?.FinalUnlocked != true))
            throw new DomainException("La Sentinelle ne peut pas annoncer ce sceau.");

        var secondary = gate ? Enum.GetValues<SideBattleRank>().Where(rank => rank != primary)
            .OrderByDescending(rank => Allies.Count(ally => !ally.IsDefeated && RankOf(ally) == rank)).First() : (SideBattleRank?)null;
        SideBattleRank[] ranks = secondary is { } rank ? [primary, rank] : [primary];
        var displayName = (gate ? "Dernière Porte" : "Sceau du Seuil") + " : " + string.Join(" et ", ranks.Select(SentinelRankName));
        var mask = ranks.Aggregate(0, (current, entry) => current | (1 << (int)entry));
        SetSentinelMarker(actor, SentinelPendingKey, displayName, mask);
        if (!gate)
        {
            actor.RemoveStatusEffect(SentinelDiscountKey);
            if (HasSentinelTalent(actor, SentinelBastion, 1) && actor.Guard == 0) actor.GainGuard(4);
        }
        return new SentinelSealPreview(actor.Id.Value, ranks, SentinelSafeRank(actor, ranks));
    }

    public SentinelSealRelease? TakeSentinelSeal(Combatant actor)
    {
        if (!IsHallSentinel(actor) || actor.IsDefeated || SentinelMarker(actor, SentinelPendingKey) is not { } marker)
            return null;

        var ranks = DecodeSentinelRanks(marker.Magnitude);
        var weakened = SentinelMarker(actor, SentinelBrokenKey) is not null;
        actor.RemoveStatusEffect(SentinelPendingKey);
        actor.RemoveStatusEffect(SentinelBrokenKey);
        foreach (var ally in Allies) ally.RemoveStatusEffect(SentinelSafeKey(actor));
        return new SentinelSealRelease(ranks, ranks.Length == 2, weakened);
    }

    public void ApplySentinelSafeMove(Combatant mover, SideBattleRank previous, SideBattleRank next)
    {
        if (mover.Side != CombatantSide.Player) return;
        foreach (var pending in ActiveSentinelSeals)
        {
            if (pending.Ranks.Count != 1 || pending.Ranks[0] != previous || pending.SafeRank != next) continue;
            var caster = RequireCombatant(pending.CasterId);
            var key = SentinelSafeKey(caster);
            if (SentinelMarker(mover, key) is not null) continue;
            mover.GainGuard(3);
            SetSentinelMarker(mover, key, "Rang sûr", 1);
        }
    }

    public void ResolveSentinelEmptySeal(Combatant caster)
    {
        if (HasSentinelTalent(caster, SentinelBastion, 2)) caster.GainGuard(4);
        if (HasSentinelTalent(caster, SentinelVerdict, 3))
            SetSentinelMarker(caster, SentinelDiscountKey, "Prochain Sceau : 6 mana", 1);
    }

    public bool NotifySentinelGuardBreak(Combatant attacker, Combatant target, int previousGuard)
    {
        if (attacker.Side == target.Side || previousGuard <= 0 || target.Guard != 0 || target.IsDefeated
            || !HasSentinelTalent(target, SentinelBastion, 5)
            || SentinelMarker(target, SentinelPendingKey) is not { } pending
            || DecodeSentinelRanks(pending.Magnitude).Length != 1
            || SentinelMarker(target, SentinelBrokenKey) is not null)
            return false;

        SetSentinelMarker(target, SentinelBrokenKey, "Sceau affaibli", 1);
        _skillCooldowns.Remove((target.Id.Value, SentinelAssiseKey));
        return true;
    }


    // Store the target guid as the source, so it remains attached across a saved encounter.
    public void RecordSentinelLintelTarget(Combatant actor, Combatant target)
    {
        if (!HasSentinelTalent(actor, SentinelVerdict, 5)) return;
        var key = SentinelLintelMark(actor);
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(key, $"Linteau : {target.DisplayName}",
            StatusEffectKind.StatModifier, StatusClockFor(actor.Id.Value), CombatTime.TicksPerTurn * 3,
            sourceCombatantId: target.Id.Value));
    }

    public static Guid? SentinelLintelTarget(Combatant actor) => SentinelMarker(actor, SentinelLintelMark(actor))?.FirstStackSourceId;
    public void ConsumeSentinelLintelTarget(Combatant actor, Combatant target)
    {
        if (SentinelLintelTarget(actor) == target.Id.Value) actor.RemoveStatusEffect(SentinelLintelMark(actor));
    }

    public void ApplySentinelSlow(Combatant actor, Combatant target, int percent)
    {
        const string key = "hall.sentinel.slow";
        if (target.IsDefeated || SentinelMarker(target, key) is { } old && old.Magnitude < -percent)
            return;
        target.ReplaceStatusEffect(CombatStatusEffect.Create(key, "Ralenti par la Sentinelle",
            StatusEffectKind.StatModifier, StatusClockFor(target.Id.Value), 2 * CombatTime.TicksPerTurn,
            magnitude: -percent, stat: CombatStat.Speed, isMagnitudePercentOfBaseStat: true,
            sourceCombatantId: actor.Id.Value));
    }

    public void ApplySentinelPressure(Combatant target) => SetSentinelMarker(target, SentinelPressureKey,
        "Sommation : dégâts infligés réduits", 1, activations: 1);

    public static decimal SentinelDamageMultiplier(Combatant actor, Combatant target, CombatantSkill skill)
    {
        var incoming = HasSentinelTalent(target, SentinelBastion, 3)
            && SentinelMarker(target, SentinelPendingKey) is { } pending && DecodeSentinelRanks(pending.Magnitude).Length == 1
            && string.Equals(skill.Category, "Magic", StringComparison.OrdinalIgnoreCase) ? .90m : 1m;
        return incoming * (SentinelMarker(actor, SentinelPressureKey) is null ? 1m : .90m);
    }
}
