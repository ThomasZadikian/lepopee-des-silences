using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string FrenzySkillKey = "skill.porteur.frenesie";
    public const string FrenzyKey = "talent.porteur.frenesie";

    public static bool IsPorteurTalentSkill(string key) =>
        key is PorteurInnate.Key or PorteurFireTalents.Gerbes or PorteurFireTalents.Veille or PorteurEarthTalents.Wall or PorteurEarthTalents.Crust or PorteurWindTalents.Slash or PorteurWindTalents.Haste or PorteurWindTalents.Tailwind or RankWideLeapSkillKey or FlurrySkillKey or LastBastionSkillKey or FrenzySkillKey or LastOathSkillKey or LastOathRiposteKey;

    private void GrantPorteurCombatTalentSkills()
    {
        if (CounterGuardPorteur is not { } porteur)
            return;
        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.RankWideLeap))
            porteur.IncludeCombatTalentSkill(CreateRankWideLeapSkill(porteur));
        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.Flurry))
            porteur.IncludeCombatTalentSkill(CreateFlurrySkill(porteur.Skills.FirstOrDefault(skill => skill.Key == "skill.basic.strike")));
        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.LastBastion))
            porteur.IncludeCombatTalentSkill(CreateLastBastionSkill());
        if (CounterGuardUpgrades.HasFlag(CounterGuardTalents.Frenzy))
            porteur.IncludeCombatTalentSkill(CreateFrenzySkill());
        if (PorteurTalentProgression.HeroicUnlocked)
            porteur.IncludeCombatTalentSkill(CreateLastOathSkill());
    }

    public static CombatantSkill CreateFrenzySkill() => CombatantSkill.Create(
        FrenzySkillKey, "Frénésie", "Buff", "Self", "Frenzy", 0, 0, 0,
        tags: ["visual:guard"], cooldown: 5, emotionalRegister: "Neutral");

    public bool HasFrenzy(Combatant actor) =>
        actor == CounterGuardPorteur && !actor.IsDefeated
        && CounterGuardUpgrades.HasFlag(CounterGuardTalents.Frenzy)
        && actor.StatusEffects.Any(effect => effect.Key == FrenzyKey);

    public void ApplyFrenzy(Combatant actor)
    {
        if (Status != CombatStatus.Active || actor != CounterGuardPorteur || actor.IsDefeated
            || !CounterGuardUpgrades.HasFlag(CounterGuardTalents.Frenzy))
            throw new DomainException("Seul le Porteur disposant du talent peut entrer en Frénésie.");

        _usedOnceSkillKeys.Remove(EquipmentTriggerKey(actor.Id.Value, HeroicSecondWindUse));
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            FrenzyKey, "Frénésie", StatusEffectKind.StatModifier, StatusClockFor(actor.Id.Value),
            2 * CombatTime.TicksPerTurn + 1, magnitude: 25, stat: CombatStat.None,
            sourceCombatantId: actor.Id.Value, sourceActionName: "Frénésie", sourceCasterName: actor.DisplayName));
    }

}
