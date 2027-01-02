using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Application.Combats.Effects;

/// <summary>Healing before any random law, capped by the target when applied.</summary>
internal static class CombatHealingMath
{
    internal static int ForSkill(Combatant actor, CombatantSkill skill, Combatant target,bool campaignBalance=false)
    {
        var baseHeal = skill.BasePowerIsPercentOfMaxVitality
            ? (int)Math.Round(target.MaxVitality * (skill.BasePower / 100.0))
            : campaignBalance?Leds.GameEngine.Domain.Combats.Tactical.CampaignCombatBalance.Healing(skill.BasePower,actor.EffectiveMagicAttack):skill.BasePower;
        return (int)Math.Round(baseHeal * SkillHealingMultiplier(actor)*(double)Leds.GameEngine.Domain.Combats.Tactical.HizumiWaterTalents.PrayerMultiplier(actor,skill));
    }

    internal static double SkillHealingMultiplier(Combatant actor) => 1.0 + actor.EffectiveHealingBonusPercent / 100.0;

    // Uncapped healing before any target-specific max-vitality rounding.
    internal static decimal EstimatedHealingPercent(Combatant actor, CombatantSkill skill) =>
        (decimal)(skill.BasePower * SkillHealingMultiplier(actor))*Leds.GameEngine.Domain.Combats.Tactical.HizumiWaterTalents.PrayerMultiplier(actor,skill);

    internal static int ForItem(Combatant target, int amount, int bonusPercent, bool percentage)
    {
        var baseHeal = percentage ? ForRevive(target, amount) : amount;
        return Math.Max(1, (int)Math.Round(baseHeal * (1.0 + bonusPercent / 100.0),
            MidpointRounding.AwayFromZero));
    }

    internal static int ForRevive(Combatant target, int percent) =>
        Math.Max(1, (int)Math.Round(target.MaxVitality * percent / 100.0,
            MidpointRounding.AwayFromZero));
}
