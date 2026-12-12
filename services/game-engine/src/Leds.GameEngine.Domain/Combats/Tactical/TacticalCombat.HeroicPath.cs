using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const CounterGuardTalents HeroicMask = (CounterGuardTalents)(1023 << 16);
    private const string HeroicLastBreathUse = "porteur.heroic.last-breath";
    private const string HeroicSecondWindUse = "porteur.heroic.second-wind";
    private const string HeroicBastionAnchorUse = "porteur.heroic.bastion-anchor";

    public static CounterGuardTalents HeroicUpgradesForRank(int points) =>
        (CounterGuardTalents)(((1 << Math.Clamp(points, 0, 10)) - 1) << 16);

    private int HeroicPoints
    {
        get
        {
            var rank = 0;
            while (rank < 10 && CounterGuardUpgrades.HasFlag((CounterGuardTalents)(1 << (16 + rank)))) rank++;
            return rank;
        }
    }

    public bool IsFrenzyTamed(Combatant actor, bool intercepting = false) =>
        HasFrenzy(actor) && CounterGuardUpgrades.HasFlag(CounterGuardTalents.TamedFrenzy)
        && (intercepting || CounterGuardProtectorId == actor.Id.Value);

    public bool TryExtendFrenzyFromInterception(Combatant protector, Combatant ally)
    {
        if (!CounterGuardUpgrades.HasFlag(CounterGuardTalents.SecondWind) || !HasFrenzy(protector)
            || (long)ally.CurrentVitality * 4 >= ally.MaxVitality
            || !TryConsumeEquipmentTrigger(protector.Id.Value, HeroicSecondWindUse))
            return false;
        var frenzy = protector.StatusEffects.First(effect => effect.Key == FrenzyKey);
        frenzy.ExtendDuration(frenzy.ExpiresAtTick + CombatTime.TicksPerTurn);
        return true;
    }

    public bool TrySaveHeroicLastBreath(Combatant target, int incoming) =>
        target == CounterGuardPorteur && !target.IsDefeated
        && CounterGuardUpgrades.HasFlag(CounterGuardTalents.LastBreath)
        && incoming - target.Guard >= target.CurrentVitality
        && TryConsumeEquipmentTrigger(target.Id.Value, HeroicLastBreathUse);

    public bool HasHeroicBranchMastery(Combatant actor, CounterGuardTalents branchTechnique) =>
        actor == CounterGuardPorteur && !actor.IsDefeated
        && CounterGuardUpgrades.HasFlag(CounterGuardTalents.BranchMastery | branchTechnique);

    public const string HeroicAnchorEffect = "porteur.heroic.anchored";

    private bool TryBlockForcedRankChange(Combatant unit)
    {
        if (!unit.HasLastBastion || !HasHeroicBranchMastery(unit, CounterGuardTalents.LastBastion)
            || !TryConsumeEquipmentTrigger(unit.Id.Value, HeroicBastionAnchorUse)) return false;
        unit.ReplaceStatusEffect(CombatStatusEffect.Create(HeroicAnchorEffect, "Ancrage", StatusEffectKind.StatModifier,
            StatusClockFor(unit.Id.Value), CombatTime.TicksPerTurn + 1,
            sourceCombatantId: unit.Id.Value, sourceActionName: LastBastionName, sourceCasterName: unit.DisplayName));
        return true;
    }

    public CounterGuardRankChange? PushHeroicEnemy(Combatant target) =>
        !target.IsDefeated && _enemies.Contains(target) && RankOf(target) < SideBattleRank.Back
            ? ChangeFormationRank(target, RankOf(target) + 1) : null;
}
