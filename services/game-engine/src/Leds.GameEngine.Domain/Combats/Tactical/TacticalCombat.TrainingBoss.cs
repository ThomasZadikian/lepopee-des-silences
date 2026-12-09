using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string TrainingBossDefinition = "developer.enemy.grand-mannequin";
    private const string TrainingBossLegacySource = TrainingBossDefinition + ".v1";
    private const string TrainingBossSourcePrefix = TrainingBossDefinition + ".v2.";
    private const int TrainingBossMaxBranchSize = 5;
    public const string TrainingBossRotation = "skill.training.boss.rotation";
    public const string TrainingBossAura = "training.boss.aura";
    public const string TrainingBossTerror = "training.boss.terror";
    public const string TrainingReferenceHeal = "skill.training.calibration.heal";
    public const string TrainingOpeningStrike = "skill.training.calibration.opening";
    private const string TrainingBossOpeningDamage = "training.boss.opening-damage";
    public const string TrainingBossWeakness = "training.boss.weakness";
    public const string TrainingBossRally = "training.boss.rally";
    private const string ReinforcementArmed = "training.boss.phase.reinforcement-armed";
    private const string ReinforcementUsed = "training.boss.phase.reinforcement";
    private const string MarchUsed = "training.boss.phase.march";
    private const string AdvanceAttack = "training.boss.advance.attack";
    private const string AdvanceDefense = "training.boss.advance.defense";
    private const string AdvanceMagicAttack = "training.boss.advance.magic-attack";
    private const string AdvanceMagicDefense = "training.boss.advance.magic-defense";
    private const int EnemyLimit = 3;

    public Combatant? TrainingBoss => _enemies.FirstOrDefault(IsTrainingBoss);
    public static bool IsTrainingBoss(Combatant unit) => TrainingBossProgressionOf(unit).HasValue;

    public static string TrainingBossSourceFor(CombatTalentProgression progression)
    {
        if (progression.BranchSize > TrainingBossMaxBranchSize) throw new ArgumentOutOfRangeException(nameof(progression));
        return FormattableString.Invariant(
            $"{TrainingBossSourcePrefix}{progression.BranchSize}.{progression.BranchRank}.{(progression.FinalUnlocked ? 1 : 0)}");
    }

    public static CombatTalentProgression? TrainingBossProgressionOf(Combatant unit)
    {
        if (unit.Side != CombatantSide.Enemy || unit.SourceDefinitionKey != TrainingBossDefinition) return null;
        if (unit.SourceKey == TrainingBossLegacySource) return new(TrainingBossMaxBranchSize, TrainingBossMaxBranchSize, true);
        if (!unit.SourceKey.StartsWith(TrainingBossSourcePrefix, StringComparison.Ordinal)) return null;
        var parts = unit.SourceKey.AsSpan(TrainingBossSourcePrefix.Length);
        // The authored branch has at most five entries, with a binary flag for
        // its final talent. The encoded actual build survives scenario reloads.
        if (parts.Length != 5 || parts[1] != '.' || parts[3] != '.' || parts[4] is not ('0' or '1')) return null;
        var size = parts[0] - '0';
        var rank = parts[2] - '0';
        var final = parts[4] == '1';
        return size is >= 0 and <= TrainingBossMaxBranchSize && rank >= 0 && rank <= size
            && (!final || (size > 0 && rank == size)) ? new(size, rank, final) : null;
    }

    public static bool HasTrainingBossTalent(Combatant unit, int rank) =>
        (TrainingBossProgressionOf(unit)?.BranchRank ?? 0) >= rank;

    public void InitializeTrainingBossAura()
    {
        if (TrainingBoss is not { IsDefeated: false } boss) return;
        foreach (var ally in _enemies.Where(ally => ally != boss))
            ApplyTrainingBossEffect(boss, ally, TrainingBossAura, "Aura menaçante", 10);
        if (TrainingBossProgressionOf(boss) is { FinalUnlocked: true })
            foreach (var hero in _allies)
                ApplyTrainingBossEffect(boss, hero, TrainingBossTerror, "Terreur", 4);
        RebuildInitiativeOrder();
    }

    private void ApplyTrainingBossEffect(Combatant boss, Combatant holder, string key, string name, int amount,
        CombatStat stat = CombatStat.None, bool percentOfBase = false, int? duration = null,
        StatusEffectKind kind = StatusEffectKind.StatModifier) =>
        holder.ReplaceStatusEffect(CombatStatusEffect.Create(key, name, kind, StatusClockFor(holder.Id.Value),
            duration ?? 1, magnitude: amount, stat: stat, isMagnitudePercentOfBaseStat: percentOfBase,
            isPermanent: duration is null, sourceCombatantId: boss.Id.Value,
            sourceActionName: name, sourceCasterName: boss.DisplayName));

    public CounterGuardRankChange? MoveTrainingBoss(SideBattleRank rank)
        => TrainingBoss is { IsDefeated: false } boss ? ChangeFormationRank(boss, rank) : null;

    public CounterGuardRankChange? AdvanceTrainingBoss()
    {
        if (TrainingBoss is not { IsDefeated: false } boss || !HasTrainingBossTalent(boss, 1) || RankOf(boss) == SideBattleRank.Front)
            return null;
        var amount = (boss.StatusEffects.FirstOrDefault(effect => effect.Key == AdvanceAttack)?.Magnitude ?? 0) + 2;
        ApplyTrainingBossEffect(boss, boss, AdvanceAttack, "Montée : attaque physique", amount, CombatStat.AttackPower, true);
        ApplyTrainingBossEffect(boss, boss, AdvanceMagicAttack, "Montée : attaque magique", amount, CombatStat.MagicAttack, true);
        ApplyTrainingBossEffect(boss, boss, AdvanceDefense, "Montée : défense physique", -amount, CombatStat.Defense, true);
        ApplyTrainingBossEffect(boss, boss, AdvanceMagicDefense, "Montée : défense magique", -amount, CombatStat.MagicDefense, true);
        return ChangeFormationRank(boss, RankOf(boss) - 1);
    }

    public CounterGuardRankChange? ReboundTrainingBoss()
    {
        if (TrainingBoss is not { IsDefeated: false } boss) return null;
        foreach (var key in new[] { AdvanceAttack, AdvanceMagicAttack, AdvanceDefense, AdvanceMagicDefense })
            boss.RemoveStatusEffect(key);
        return ChangeFormationRank(boss, SideBattleRank.Back);
    }

    public CounterGuardRankChange? TryWeakenTrainingBoss(Combatant target, int vitalityDamage)
    {
        if (vitalityDamage <= 0 || !HasTrainingBossTalent(target, 5)
            || target.IsDefeated || RankOf(target) != SideBattleRank.Front) return null;

        var previous = target.StatusEffects.FirstOrDefault(effect => effect.Key == TrainingBossOpeningDamage)?.Magnitude ?? 0;
        var cumulative = (long)previous + vitalityDamage;
        if (cumulative * 100 < (long)target.MaxVitality * 15)
        {
            // An effect travels with the combatant on replay/reload; leaving the rank clears it.
            ApplyTrainingBossEffect(target, target, TrainingBossOpeningDamage, "Dégâts cumulés à l’avant", (int)cumulative);
            return null;
        }
        // Status ticks run at activation start. Expire at the third start, after two skipped turns.
        ApplyTrainingBossEffect(target, target, TrainingBossWeakness, "Faiblesse", 15,
            duration: CombatTime.TicksPerTurn * 3, kind: StatusEffectKind.Stun);
        foreach (var ally in _enemies.Where(ally => ally != target && !ally.IsDefeated))
            ApplyTrainingBossEffect(target, ally, TrainingBossRally, "Sursaut des mannequins", 5);
        return ChangeFormationRank(target, SideBattleRank.Back);
    }

    private static void ResetTrainingBossOpening(Combatant unit) =>
        unit.RemoveStatusEffect(TrainingBossOpeningDamage);

    public Combatant? TrainingBossShieldFor(Combatant target) =>
        HasTrainingBossTalent(target, 4) && !target.IsDefeated && RankOf(target) == SideBattleRank.Back
            ? _enemies.Where(ally => ally != target && !ally.IsDefeated)
                .OrderBy(ally => RankOf(ally)).ThenBy(ally => PositionOf(ally.Id.Value).Slot).FirstOrDefault()
            : null;

    public bool TryStartTrainingBossMarch() =>
        TrainingBoss is { IsDefeated: false, IsStunned: false } boss && boss.CurrentVitality * 4 <= boss.MaxVitality
        && _usedOnceSkillKeys.Add(MarchUsed);

    public bool TrainingBossCanSummon =>
        TrainingBoss is { IsDefeated: false } boss && (boss.CurrentVitality * 2 <= boss.MaxVitality
            || HasUsedOnceSkill(ReinforcementArmed)) && !HasUsedOnceSkill(ReinforcementUsed);

    public bool TryAddTrainingBossReinforcement(Combatant reinforcement)
    {
        if (!TrainingBossCanSummon || TrainingBoss is not { } boss || reinforcement.Side != CombatantSide.Enemy) return false;
        _usedOnceSkillKeys.Add(ReinforcementArmed);
        var occupied = _enemies.Where(unit => !unit.IsDefeated).Select(unit => PositionOf(unit.Id.Value).Slot).ToHashSet();
        if (occupied.Count >= EnemyLimit) return false;
        var slot = Enumerable.Range(0, EnemyLimit).First(candidate => !occupied.Contains(candidate));
        _usedOnceSkillKeys.Add(ReinforcementUsed);
        _enemies.Add(reinforcement);
        _positions.Add(reinforcement.Id.Value, new(SideBattleRank.Front, slot));
        _activationCounts.Add(reinforcement.Id.Value, 0);
        _lastActivationUsedMagic.Add(reinforcement.Id.Value, false);
        ApplyTrainingBossEffect(boss, reinforcement, TrainingBossAura, "Aura menaçante", 10);
        if (boss.StatusEffects.Any(effect => effect.Key == TrainingBossWeakness))
            ApplyTrainingBossEffect(boss, reinforcement, TrainingBossRally, "Sursaut des mannequins", 5);
        // As with revival, a new unit joins initiative on the next round.
        return true;
    }

    private void CleanTrainingBossEffects(Combatant defeated)
    {
        if (!IsTrainingBoss(defeated)) return;
        foreach (var unit in AllCombatants)
        {
            unit.RemoveStatusEffect(TrainingBossAura);
            unit.RemoveStatusEffect(TrainingBossTerror);
            unit.RemoveStatusEffect(TrainingBossRally);
        }
    }

    public void ApplyTrainingBossSlow(Combatant boss, Combatant target) =>
        ApplyTrainingBossEffect(boss, target, "training.boss.rotation.slow", "Ralentissement",
            -15, CombatStat.Speed, true, CombatTime.TicksPerTurn * 2);
}
