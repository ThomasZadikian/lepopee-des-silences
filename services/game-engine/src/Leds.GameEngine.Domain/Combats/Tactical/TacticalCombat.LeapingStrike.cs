using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string RankWideLeapSkillKey = "skill.porteur.bond";

    public static CombatantSkill CreateRankWideLeapSkill(Combatant actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var basicStrike = actor.Skills.FirstOrDefault(skill =>
            string.Equals(skill.Key, "skill.basic.strike", StringComparison.OrdinalIgnoreCase));
        return CombatantSkill.Create(RankWideLeapSkillKey, "Bond", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: basicStrike?.BasePower ?? 7,
            tags: ["melee", "visual:leap"], category: "Physical",
            tacticalAreaShape: TacticalAreaShape.Cross, emotionalRegister: basicStrike?.EmotionalRegister ?? "Neutral");
    }

    public const string LeapingStrikeExposureKey = "talent.porteur.bond.expose";
    public const string LeapingStrikeExposureName = "Exposé";
    public const string LeapingStrikeVigilanceKey = "talent.porteur.bond.hyper-attentif";
    public const string LeapingStrikeVigilanceName = "Hyper attentif";

    /// <summary>The commitment exposes the Porteur even when the attack misses.</summary>
    public void ApplyLeapingStrikeExposure(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated
            || (CounterGuardUpgrades & (CounterGuardTalents.LeapingStrike | CounterGuardTalents.RankWideLeap)) == 0)
            return;

        var clock = StatusClockFor(actor.Id.Value);
        const int duration = CombatTime.TicksPerTurn + 1;
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            LeapingStrikeExposureKey, LeapingStrikeExposureName, StatusEffectKind.StatModifier,
            clock, duration,
            magnitude: 10, stat: CombatStat.PhysicalDamageTakenPercent,
            sourceCombatantId: actor.Id.Value, sourceActionName: "Bond", sourceCasterName: actor.DisplayName));

    }

    private void ApplyVigilantFormation(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.VigilantLeap))
            return;

        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            LeapingStrikeVigilanceKey, LeapingStrikeVigilanceName, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), CombatTime.TicksPerTurn,
            magnitude: 10, stat: CombatStat.Evasion,
            sourceCombatantId: actor.Id.Value, sourceActionName: LeapingStrikeVigilanceName, sourceCasterName: actor.DisplayName));
    }

    private void ExpireLeapingStrikeExposure(Combatant actor)
    {
        var exposure = actor.StatusEffects.FirstOrDefault(effect => effect.Key == LeapingStrikeExposureKey);
        if (exposure is not null && StatusClockFor(actor.Id.Value) >= exposure.ExpiresAtTick - 1)
            actor.RemoveStatusEffect(LeapingStrikeExposureKey);
    }

    private static void ClearLeapingStrikeExposure(Combatant actor)
    {
        actor.RemoveStatusEffect(LeapingStrikeExposureKey);
        actor.RemoveStatusEffect(LeapingStrikeVigilanceKey);
    }
}
