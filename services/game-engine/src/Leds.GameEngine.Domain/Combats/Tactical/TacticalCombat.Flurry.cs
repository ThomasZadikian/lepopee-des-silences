using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string FlurrySkillKey = "skill.porteur.rafale";
    public const string FlurryEffectKey = "talent.porteur.dechaine";
    public const string FlurryEffectName = "Déchaîné";
    public const int FlurryHitCount = 3;
    public const decimal FlurryDamageFraction = .75m;
    public const int FlurryStackPercent = 2;

    public static CombatantSkill CreateFlurrySkill(CombatantSkill? normalAttack = null) =>
        CombatantSkill.Create(FlurrySkillKey, "Rafale", "Damage", "SingleEnemy", "Damage",
            manaCost: 0, chargeCost: 0, basePower: normalAttack?.BasePower ?? 7,
            tags: ["melee", "visual:sword"], category: "Physical", tacticalRange: 1, cooldown: 1,
            emotionalRegister: normalAttack?.EmotionalRegister ?? "Neutral");

    public bool IsPorteurFlurry(Combatant actor, CombatantSkill skill) =>
        skill.Key == FlurrySkillKey && CounterGuardUpgrades.HasFlag(CounterGuardTalents.Flurry)
        && actor == CounterGuardPorteur && !actor.IsDefeated;

    public void ApplyFlurryMomentum(Combatant actor)
    {
        if (actor.IsDefeated || actor != CounterGuardPorteur || Status != CombatStatus.Active
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.Flurry))
            return;

        var old = actor.StatusEffects.FirstOrDefault(effect => effect.Key == FlurryEffectKey);
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            FlurryEffectKey, FlurryEffectName, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), durationTicks: 2 * CombatTime.TicksPerTurn + 1,
            magnitude: FlurryStackPercent, stacks: Math.Min(5, (old?.Stacks ?? 0) + 1),
            stat: CombatStat.Speed, isMagnitudePercentOfBaseStat: true,
            sourceCombatantId: actor.Id.Value, sourceActionName: "Rafale", sourceCasterName: actor.DisplayName));
    }

    public static decimal FlurryOutgoingDamageMultiplier(Combatant actor) =>
        actor.StatusEffects.FirstOrDefault(effect => effect.Key == FlurryEffectKey) is { } effect
            ? 1m + effect.Magnitude * effect.Stacks / 100m : 1m;

    private static bool UsesFullOwnerTurnCooldown(string skillKey) =>
        skillKey == TrainingBossRotation ||
        skillKey is FlurrySkillKey or FrenzySkillKey or WatcherInquisition or WatcherWard or WatcherLantern or WatcherSight or WatcherVigil
            or PlateauStep or PlateauRevers or PlateauRenverse or PlateauGrandService
            or ButlerBow or ButlerFearBow or ButlerCall or ButlerTea
        || IsSentinelActionCooldown(skillKey) || MinaCombatKit.IsFullOwnerTurnCooldown(skillKey)
        || ManeTalents.IsFullOwnerTurnCooldown(skillKey) || ThomasTalents.IsSkill(skillKey)||SatyrTalents.IsIceSkill(skillKey);

    private void AdvanceFullOwnerTurnCooldowns(Guid combatantId)
    {
        foreach (var key in _skillCooldowns.Keys.Where(key => key.CombatantId == combatantId
                     && UsesFullOwnerTurnCooldown(key.SkillKey)).ToArray())
        {
            if (_skillCooldowns[key] <= 1)
                _skillCooldowns.Remove(key);
            else
                _skillCooldowns[key]--;
        }
    }
}
