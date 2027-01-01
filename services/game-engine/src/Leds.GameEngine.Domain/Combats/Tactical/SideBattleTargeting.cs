namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Range and areas are defined by rank alone; per-fighter slots never change reach.</summary>
public static class SideBattleTargeting
{
    public static IEnumerable<Combatant> LegalCenters(
        TacticalCombat combat, Combatant actor, CombatantSkill skill)
    {
        if (skill.TargetingType == "Self" || skill.TacticalAreaShape == TacticalAreaShape.Map)
            return [actor];
        if (skill.Key == MinaCombatKit.GoldExperience && MinaCombatKit.IsCritical(actor))
            return actor.IsDefeated ? [] : [actor];

        if (skill.Key == ManeTalents.Pity) return ManeTalents.PityTargets(combat, actor);

        if (skill.Key == ThomasTalents.Link)
            return combat.Allies.Where(other => other != actor && !other.IsDefeated
                && ThomasTalents.Effect(other, ThomasTalents.AllyProtection)?.FirstStackSourceId == actor.Id.Value);

        if(MinaEarthTalents.IsDirectHostile(actor,skill)&&combat.ActiveMinaGolem is {} golem)return [golem];
        var hostile = IsHostile(skill.TargetingType);
        if(actor.Side==CombatantSide.Enemy&&hostile&&skill.TargetingType=="SingleEnemy"
            &&combat.Allies.FirstOrDefault(SatyrTalents.Attracts) is {} colossus)
            return CanReach(combat,actor,skill,colossus)?[colossus]:[];
        return combat.Allies.Concat(combat.Enemies)
            .Where(other => !other.IsDefeated && (skill.TargetingType == "AllyOrEnemy" || (actor.Side != other.Side) == hostile))
            .Where(other => (skill.Key is not (TacticalCombat.WatcherWard or ThomasTalents.Analyst) || other != actor) && CanReach(combat, actor, skill, other))
            .OrderBy(other => combat.PositionOf(other.Id.Value).Slot);
    }

    public static IReadOnlyCollection<Combatant> ResolveTargets(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Guid? targetId)
    {
        var centers = LegalCenters(combat, actor, skill).ToList();
        var target = centers.FirstOrDefault(other => other.Id.Value == targetId);
        if (target is null)
            return [];

        if (ManeTalents.ExpandTargets(combat, actor, skill, target) is { } maneTargets) return maneTargets;

        if (skill.Key == AnnexEnemySkills.Fork)
        {
            var rank=combat.RankOf(target);
            return new[]{target}.Concat(centers.Where(o=>o!=target&&Math.Abs((int)combat.RankOf(o)-(int)rank)<=1)
                .OrderBy(o=>Math.Abs((int)combat.RankOf(o)-(int)rank)).ThenBy(o=>combat.PositionOf(o.Id.Value).Slot).Take(1)).ToArray();
        }

        if (skill.Key == TacticalCombat.PlateauGrandService)
            return TacticalCombat.PlateauTargets(combat, actor, skill, target);

        // The Particule's global wave is hostile only. Other historical Map
        // abilities deliberately affect both sides and retain that contract.
        if (skill.Key is PrologueEnemySkills.Whisper or PrologueEnemySkills.FlameBreath)
            return combat.Allies.Concat(combat.Enemies)
                .Where(other => !other.IsDefeated && other.Side != actor.Side).ToArray();

        var shape = skill.TacticalAreaShape;
        if (shape == TacticalAreaShape.Map)
        {
            return combat.Allies.Concat(combat.Enemies)
                .Where(other => !other.IsDefeated && CanReach(combat, actor, skill, other) &&
                    (skill.TargetingType=="AllEnemies"?other.Side!=actor.Side:skill.TargetingType=="AllAllies"?other.Side==actor.Side:true))
                .ToList();
        }

        if (skill.TargetingType == "Self")
            return [actor];

        // Cross catches a rank; Diamond also catches adjacent ranks, but no physical
        // area effect hits someone a physical attack cannot reach from the source rank.
        return InRankArea(combat, target, centers, shape);
    }

    public static bool IsHostile(string targetingType) =>
        targetingType switch
        {
            "SingleEnemy" or "AllEnemies" => true,
            "Self" or "SingleAlly" or "AllAllies" or "AllyOrEnemy" => false,
            _ => throw new Leds.GameEngine.Domain.Common.DomainException(
                $"Unsupported targeting type: {targetingType}.")
        };

    public static bool CanReach(TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target) =>
        IsDedicatedBond(skill) ? !actor.IsDefeated && IsLeapingStrike(combat, actor, skill, target)
            : actor.Side == target.Side
            || (actor.Side == CombatantSide.Player && TacticalCombat.IsHallHimlit(target))
            || MinaEarthTalents.IsGolem(target) && (MinaEarthTalents.IsDirectHostile(actor,skill)||actor.Side!=target.Side&&skill.TacticalAreaShape==TacticalAreaShape.Map)
            || MinaCombatKit.CanIgnoreRank(actor, skill)
            || skill.Key is AnnexEnemySkills.Shard or AnnexEnemySkills.Stones or AnnexEnemySkills.Emerge
            || TacticalCombat.IsPlateauRanged(skill)
            || (TacticalCombat.IsTrainingBoss(actor) && skill.Key == TacticalCombat.TrainingBossRotation)
            || (TacticalCombat.WatcherTalent(actor, "Inquisition", 4)
                && TacticalCombat.WatcherStatus(target, TacticalCombat.WatcherSentence)?.FirstStackSourceId == actor.Id.Value)
            || !UsesOrdinaryRankReach(skill)
            || SideBattleRanks.CanReachPhysically(combat.RankOf(actor), combat.RankOf(target))
            || IsLeapingStrike(combat, actor, skill, target);

    // A magical base attack still uses melee rank reach. Temps dérobé keeps Rémanence's
    // authored reach restriction when CanIgnoreRank does not explicitly override it.
    private static bool UsesOrdinaryRankReach(CombatantSkill skill) =>
        string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        || TacticalBasicAttack.Is(skill) || skill.Key == MinaCombatKit.StandProud;

    public static bool IsDedicatedBond(CombatantSkill skill) =>
        string.Equals(skill.Key, TacticalCombat.RankWideLeapSkillKey, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The dedicated technique and the passive extension of basic Attack are independent.
    /// Starting legality is checked separately so a resolved rank-wide Bond keeps its scale on
    /// every recipient, even if an earlier hit in that same row spent a reflected-damage effect.
    /// </summary>
    public static bool IsLeapingStrike(TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target)
    {
        if (combat.CounterGuardPorteur != actor || target.Side != CombatantSide.Enemy || target.IsDefeated)
            return false;

        if (IsDedicatedBond(skill))
            return combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.RankWideLeap);

        return !actor.IsDefeated && combat.CounterGuardUpgrades.HasFlag(CounterGuardTalents.LeapingStrike)
            && TacticalBasicAttack.IsAnyBasicKey(skill.Key)
            && TacticalCombat.IsCounterGuardInterceptable(skill)
            && TacticalCombat.IsCounterGuardMelee(skill)
            && combat.RankOf(actor) is SideBattleRank.Middle or SideBattleRank.Back
            && !SideBattleRanks.CanReachPhysically(combat.RankOf(actor), combat.RankOf(target));
    }

    public static IReadOnlyCollection<Combatant> InRankArea(
        TacticalCombat combat, Combatant target, IEnumerable<Combatant> eligible, TacticalAreaShape shape)
    {
        if (shape == TacticalAreaShape.Single)
            return [target];

        var rank = combat.RankOf(target);
        return eligible
            .Where(other => shape == TacticalAreaShape.Map
                || Math.Abs((int)combat.RankOf(other) - (int)rank)
                    <= (shape == TacticalAreaShape.Cross ? 0 : 1))
            .ToList();
    }
}
