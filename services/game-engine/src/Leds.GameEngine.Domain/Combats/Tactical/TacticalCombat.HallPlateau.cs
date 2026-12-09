using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string PlateauDefinition = "canon.enemy.porteur-plateau";
    public const string PlateauService = "skill.hall.plateau.service";
    public const string PlateauStep = "skill.hall.plateau.step";
    public const string PlateauRevers = "skill.hall.plateau.revers";
    public const string PlateauRenverse = "skill.hall.plateau.renverse";
    public const string PlateauGrandService = "skill.hall.plateau.grand-service";
    public const string PlateauAngleKey = "hall.plateau.angle";
    public const string PlateauDelayKey = "hall.plateau.delay";
    private const string PlateauHealingDelayKey = "hall.plateau.healing-delay";

    public const string PlateauMobilityBranch = "Service en salle";
    public const string PlateauBreakerBranch = "Casse-service";
    public const string PlateauDelayBranch = "Service interrompu";

    public static bool IsHallPlateau(Combatant actor) => actor.Side == CombatantSide.Enemy
        && actor.EnemyTalents is not null && actor.SourceDefinitionKey == PlateauDefinition;

    public static bool PlateauTalent(Combatant actor, string branch, int rank) =>
        IsHallPlateau(actor) && actor.EnemyTalents is { } tree && tree.BranchName == branch && tree.BranchRank >= rank;

    public static bool IsPlateauRanged(CombatantSkill skill) =>
        skill.Key is PlateauService or PlateauRenverse or PlateauGrandService;

    public static IReadOnlyCollection<Combatant> PlateauTargets(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, Combatant primary)
    {
        if (skill.Key != PlateauGrandService) return [primary];
        var rank = combat.RankOf(primary);
        var secondary = combat.AllCombatants
            .Where(other => !other.IsDefeated && other.Side != actor.Side && other.Id != primary.Id
                && Math.Abs((int)combat.RankOf(other) - (int)rank) == 1)
            .OrderBy(other => other.CurrentVitality)
            .ThenBy(other => combat.PositionOf(other.Id.Value).Slot)
            .ThenBy(other => other.Id.Value)
            .FirstOrDefault();
        return secondary is null ? [primary] : [primary, secondary];
    }

    public CounterGuardRankChange? PlateauStepTo(Combatant actor, SideBattleRank rank)
    {
        if (!IsHallPlateau(actor) || actor.IsDefeated || actor.IsImmobilized) return null;
        var change = ChangeFormationRank(actor, rank);
        if (change is null) return null;
        if (PlateauTalent(actor, PlateauMobilityBranch, 3) && actor.Guard < 4)
            actor.GainGuard(4 - actor.Guard);
        if (PlateauTalent(actor, PlateauMobilityBranch, 5))
            actor.ReplaceStatusEffect(PlateauStatus(actor, actor, PlateauAngleKey, "Angle de service",
                20, 0, CombatStat.None, PlateauStep));
        return change;
    }

    public CounterGuardRankChange? PlateauMoveAfterService(Combatant actor)
    {
        if (!PlateauTalent(actor, PlateauMobilityBranch, 1)) return null;
        var rank = RankOf(actor);
        if (rank == SideBattleRank.Front && !PlateauTalent(actor, PlateauMobilityBranch, 2)) return null;
        return PlateauStepTo(actor, rank == SideBattleRank.Front ? SideBattleRank.Middle : rank - 1);
    }

    public CounterGuardRankChange? PlateauReversPush(Combatant target) =>
        target.IsDefeated || RankOf(target) == SideBattleRank.Back ? null : ChangeFormationRank(target, RankOf(target) + 1);

    public static bool HasPlateauAngle(Combatant actor) =>
        actor.StatusEffects.Any(effect => effect.Key == PlateauAngleKey);
    public static void ConsumePlateauAngle(Combatant actor) => actor.RemoveStatusEffect(PlateauAngleKey);
    public static bool HasPlateauDelay(Combatant target) =>
        target.StatusEffects.Any(effect => effect.Key == PlateauDelayKey);
    public static bool IsPlateauExposed(Combatant target) =>
        target.StatusEffects.Any(effect => effect.Key == LeapingStrikeExposureKey);

    public void ApplyPlateauExposure(Combatant target, Combatant source, string action)
    {
        if (target.IsDefeated) return;
        // The global Exposé key deliberately refreshes rather than adding a second +10%.
        target.ReplaceStatusEffect(PlateauStatus(target, source, LeapingStrikeExposureKey, "Exposé",
            10, 1, CombatStat.PhysicalDamageTakenPercent, action));
        if (target == CounterGuardPorteur && CounterGuardUpgrades.HasFlag(CounterGuardTalents.VigilantLeap))
            target.ReplaceStatusEffect(PlateauStatus(target, source, LeapingStrikeVigilanceKey, LeapingStrikeVigilanceName,
                10, 1, CombatStat.Evasion, action));
    }

    public void ApplyPlateauDelay(Combatant target, Combatant source, int speedPenalty, string action)
    {
        if (target.IsDefeated) return;
        var existing = target.StatusEffects.FirstOrDefault(effect => effect.Key == PlateauDelayKey);
        // Do not weaken a stronger Retard when a subsequent single-target Service refreshes it.
        var amount = Math.Max(speedPenalty, -existing?.Magnitude ?? 0);
        target.ReplaceStatusEffect(PlateauStatus(target, source, PlateauDelayKey, "Retard de service",
            -amount, 2, CombatStat.Speed, action, percentOfBase: true));
        if (PlateauTalent(source, PlateauDelayBranch, 2))
            target.ReplaceStatusEffect(PlateauStatus(target, source, PlateauHealingDelayKey, "Soin contrarié",
                -15, 2, CombatStat.HealingBonus, action));
    }

    private CombatStatusEffect PlateauStatus(
        Combatant target, Combatant source, string key, string display, int amount, int turns, CombatStat stat,
        string action, bool percentOfBase = false) =>
        CombatStatusEffect.Create(key, display, StatusEffectKind.StatModifier, StatusClockFor(target.Id.Value),
            turns * CombatTime.TicksPerTurn + 1, amount, stat: stat, isMagnitudePercentOfBaseStat: percentOfBase,
            isPermanent: turns == 0, sourceCombatantId: source.Id.Value, sourceActionName: action,
            sourceCasterName: source.DisplayName);
}
