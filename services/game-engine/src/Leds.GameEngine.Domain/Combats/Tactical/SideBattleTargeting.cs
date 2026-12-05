namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Range and areas are defined by rank alone; per-fighter slots never change reach.</summary>
public static class SideBattleTargeting
{
    public static IEnumerable<Combatant> LegalCenters(
        TacticalCombat combat, Combatant actor, CombatantSkill skill)
    {
        if (skill.TargetingType == "Self" || skill.TacticalAreaShape == TacticalAreaShape.Map)
            return [actor];

        var hostile = IsHostile(skill.TargetingType);
        return combat.Allies.Concat(combat.Enemies)
            .Where(other => !other.IsDefeated && ((actor.Side != other.Side) == hostile))
            .Where(other => CanReach(combat, actor, skill, other))
            .OrderBy(other => combat.PositionOf(other.Id.Value).Slot);
    }

    public static IReadOnlyCollection<Combatant> ResolveTargets(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Guid? targetId)
    {
        var centers = LegalCenters(combat, actor, skill).ToList();
        var target = centers.FirstOrDefault(other => other.Id.Value == targetId);
        if (target is null)
            return [];

        var shape = skill.TacticalAreaShape;
        if (shape == TacticalAreaShape.Map)
        {
            return combat.Allies.Concat(combat.Enemies)
                .Where(other => !other.IsDefeated && CanReach(combat, actor, skill, other))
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
            "Self" or "SingleAlly" or "AllAllies" => false,
            _ => throw new Leds.GameEngine.Domain.Common.DomainException(
                $"Unsupported targeting type: {targetingType}.")
        };

    public static bool CanReach(TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant target) =>
        actor.Side == target.Side
        || !string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        || SideBattleRanks.CanReachPhysically(combat.RankOf(actor), combat.RankOf(target));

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
