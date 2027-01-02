using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Effects;

public sealed partial class CombatSkillEffectResolver
{
    // Intrinsic multipliers shared by actual casts, targeted forecasts and
    // the generic card. These do not ask about a selected enemy.
    private static decimal IntrinsicSkillDamageMultiplier(ICombatContext combat, Combatant actor, CombatantSkill skill) =>
        ((skill.Key is ManeTalents.Compassion or HizumiLightTalents.Prayer) ? ManeTalents.CompassionAttackMultiplier(skill)
        : skill.Key == AnnexEnemySkills.Silk ? 1.30m
        : GhostEnemySkills.HasTrinket(combat, actor, skill) ? 1.05m : 1m)
        * SatyrTalents.FrictionMultiplier(actor,skill)*HizumiWaterTalents.PrayerMultiplier(actor,skill);

    private static decimal CasterConditionMultiplier(ICombatContext combat, Combatant actor) =>
        FrenzyOutgoingDamageMultiplier(combat, actor)
        * TacticalCombat.FlurryOutgoingDamageMultiplier(actor)
        * (1m + actor.TrainingBossEffectMagnitude(TacticalCombat.TrainingBossRally) / 100m)
        * (1m + (TacticalCombat.WatcherStatus(actor, TacticalCombat.WatcherFury)?.Magnitude ?? 0) / 100m);

    /// <summary>Read-only projection using canonical impact math with defense
    /// and recipient-specific multipliers absent. A damage estimate is for
    /// one recipient, including the complete sequence for multi-hit attacks.</summary>
    public static SkillMagnitudeDto PreviewMagnitude(TacticalCombat battle, Combatant actor, CombatantSkill skill)
    {
        if (skill.Key == AnnexEnemySkills.Stones)
            skill = AnnexEnemySkills.StoneThrow(AnnexEnemySkills.StoneCount(actor));
        if(battle.UsesCampaignBalance)skill=CampaignCombatBalance.Skill(skill);

        CombatantSkill? damage = skill.Key switch
        {
            ThomasTalents.Analyst => ThomasTalents.AnalystDamage(skill),
            ThomasTalents.Synthesis => ThomasTalents.SynthesisDamage(skill),
            ManeTalents.Compassion or ManeTalents.Pity or ManeTalents.Judgement or HizumiLightTalents.Prayer => ManeTalents.DamageForm(skill),
            HizumiWaterTalents.Wave=>HizumiWaterTalents.WaveDamage(skill),
            HizumiLightTalents.Halo when HizumiLightTalents.Has(skill,5)=>HizumiLightTalents.DawnForm(skill),
            TacticalCombat.ButlerFearBow or TacticalCombat.ButlerTea => skill,
            PorteurEarthTalents.Wall when PorteurEarthTalents.Has(actor,3)=>PorteurEarthTalents.BlastSkill(),
            _ => ResolveEffectType(skill) == "Damage" ? skill : null,
        };
        CombatantSkill? healing = skill.Key switch
        {
            ManeTalents.Compassion => ManeTalents.HealForm(skill, ManeTalents.CompassionHealingPercent(skill)),
            HizumiLightTalents.Prayer when ManeTalents.Has(skill,3,1)=>ManeTalents.HealForm(skill,6),
            HizumiLightTalents.Prayer or HizumiLightTalents.Halo=>HizumiLightTalents.HealForm(skill),
            ManeTalents.BrotherlyLove or ManeTalents.Judgement => ManeTalents.HealForm(skill, 25),
            MinaCombatKit.StandProud when skill.Tags.Contains("mina.crazy-diamond.2") => MinaCombatKit.StandProudHealing(skill),
            _ => ResolveEffectType(skill) == "Heal" ? skill : null,
        };

        // No incoming defense, protection, affinity, guard, HP cap, critical
        // or RNG. Analysis exposure/repeat, rank-based target penalties,
        // drains and periodic effects are explained separately in the text.
        int? amount = null;
        int hits = 1;
        int? maxHits=null,maxDamage=null;
        if (damage is not null)
        {
            int power = ResolveTacticalPower(battle, actor, damage, target: null);
            decimal multiplier = CasterConditionMultiplier(battle, actor)
                * ThomasTalents.OutgoingMultiplier(battle, actor, null, damage)
                * ManeTalents.DirectDamageMultiplier(actor, null)
                * MinaCombatKit.OutgoingDamageMultiplier(actor, damage)
                * IntrinsicSkillDamageMultiplier(battle, actor, damage) * MinaEarthTalents.ReinforcementDamage(battle,actor,damage);
            decimal elan = battle.CounterGuardResolveMultiplier(actor);
            if(MinaWindTalents.Sweeps(actor,damage))
            {
                hits=MinaWindTalents.WhirlwindMinHits;maxHits=MinaWindTalents.WhirlwindMaxHits;
                int first=ScaleDamage(power,multiplier*elan),each=ScaleDamage(power,multiplier);
                amount=first+each*(hits-1);maxDamage=first+each*(maxHits.Value-1);
            }
            else if (battle.IsPorteurFlurry(actor, damage))
            {
                hits = TacticalCombat.FlurryHitCount;
                // Each landed strike adds a stack for the next one and only
                // the first eligible impact uses the stored resolve bonus.
                var flurry = actor.StatusEffects.FirstOrDefault(e => e.Key == TacticalCombat.FlurryEffectKey);
                int stacks = flurry?.Stacks ?? 0;
                decimal unstacked = multiplier / TacticalCombat.FlurryOutgoingDamageMultiplier(actor);
                amount = 0;
                for (int i = 0; i < hits; i++)
                {
                    amount += ScaleDamage(power, unstacked
                        * (1m + TacticalCombat.FlurryStackPercent * Math.Min(5, stacks + i) / 100m)
                        * TacticalCombat.FlurryDamageFraction * (i == 0 ? elan : 1m));
                }
            }
            else
            {
                amount = ScaleDamage(power, multiplier * elan);
                if(MinaDarkTalents.Echoes(actor,damage))
                {
                    hits=2;
                    amount=(int)Math.Min(int.MaxValue,(long)amount.Value+MinaDarkTalents.EchoDamage(amount.Value));
                }
            }
        }

        return new SkillMagnitudeDto(
            BasePower: damage?.BasePower,
            EstimatedDamage: amount,
            BaseHealingPower: healing?.BasePower,
            EstimatedHealing: healing is { BasePowerIsPercentOfMaxVitality: false }
                ? battle.HealingBlocked ? 0 : CombatHealingMath.ForSkill(actor, healing, actor,battle.UsesCampaignBalance) : null,
            EstimatedHealingPercent: healing is { BasePowerIsPercentOfMaxVitality: true }
                ? battle.HealingBlocked ? 0m : CombatHealingMath.EstimatedHealingPercent(actor, healing) : null,
            BaseGuardPower: skill.Key is HizumiWaterTalents.Shield or HizumiWaterTalents.Wave?skill.BasePower:null,
            EstimatedGuard: skill.Key is HizumiWaterTalents.Shield or HizumiWaterTalents.Wave?CombatHealingMath.ForSkill(actor,HizumiWaterTalents.GuardForm(skill),actor,battle.UsesCampaignBalance):null,
            Hits: hits,MaxHits:maxHits,EstimatedDamageMax:maxDamage);
    }
}
