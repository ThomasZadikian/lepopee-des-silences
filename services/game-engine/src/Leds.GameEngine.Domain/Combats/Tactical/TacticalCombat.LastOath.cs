using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string LastOathTalentKey = "porteur.heroic.1";
    public const string LastOathSkillKey = "skill.porteur.last-oath";
    public const string LastOathRiposteKey = "skill.porteur.last-oath.riposte";
    public const string LastOathArmedEffectKey = "porteur.last-oath.armed";
    public const string LastOathName = "Dernier serment";
    public const string LastOathDescription = "Utilisable sous Frénésie. Jusqu’à son prochain tour, le Porteur annule le premier coup physique direct monocible qui touche un autre allié. S’il peut agir, il riposte sur tout le rang de l’attaquant, même à distance. L’Élan de garde renforce toute l’entaille et est dépensé une seule fois si elle inflige des dégâts.";

    private static CombatantSkill CreateLastOathSkill() => CombatantSkill.Create(
        LastOathSkillKey, LastOathName, "Buff", "Self", "LastOath", 0, 0, 0,
        tags: ["visual:guard"], emotionalRegister: "Neutral");

    public string? LastOathUnavailableReason(Combatant actor)
    {
        if (actor != CounterGuardPorteur || actor.IsDefeated || !PorteurTalentProgression.HeroicUnlocked)
            return "Dernier serment requiert le talent héroïque du Porteur.";
        if (!HasFrenzy(actor))
            return "Dernier serment requiert Frénésie active.";
        return _allies.Any(ally => ally != actor && !ally.IsDefeated)
            ? null : "Aucun autre allié en vie à protéger.";
    }

    private static bool HasArmedLastOath(Combatant actor) =>
        actor.StatusEffects.Any(effect => effect.Key == LastOathArmedEffectKey);

    public void PrepareLastOath(Combatant actor)
    {
        if (LastOathUnavailableReason(actor) is { } reason)
            throw new DomainException(reason);
        if (Status != CombatStatus.Active || ActiveCombatantId != actor.Id.Value || TurnStateOf(actor.Id.Value).HasActed)
            throw new DomainException("Le Porteur n’a pas la main.");

        CounterGuardProtectorId = actor.Id.Value;
        // The same lifetime as the stance; cleared on interception, turn start or K.O.
        actor.ReplaceStatusEffect(CombatStatusEffect.Create(
            LastOathArmedEffectKey, LastOathName, StatusEffectKind.StatModifier,
            StatusClockFor(actor.Id.Value), durationTicks: 0, magnitude: 0, stat: CombatStat.None,
            isPermanent: true, sourceCombatantId: actor.Id.Value, sourceActionName: LastOathName,
            sourceCasterName: actor.DisplayName));
    }
}
