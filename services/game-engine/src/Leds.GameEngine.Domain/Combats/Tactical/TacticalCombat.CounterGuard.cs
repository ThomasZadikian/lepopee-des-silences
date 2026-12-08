using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string CounterGuardSkillKey = "skill.porteur.counter-guard";
    public const string CounterGuardRiposteKey = "skill.porteur.counter-guard.riposte";
    public const string CounterGuardName = "Contre-garde";
    public const string CounterGuardRiposteName = "Riposte";

    public Guid? CounterGuardProtectorId { get; private set; }

    /// <summary>The playable Porteur, not just any ally with a guard role or similar name.</summary>
    public Combatant? CounterGuardPorteur => Protagonist is { } protagonist &&
        (string.Equals(protagonist.SourceKey, "character.player.self", StringComparison.OrdinalIgnoreCase)
         || string.Equals(protagonist.SourceKey, "player.self", StringComparison.OrdinalIgnoreCase))
        ? protagonist : null;

    public string? CounterGuardUnavailableReason(Guid actorId)
    {
        if (CounterGuardPorteur is not { IsDefeated: false } porteur || porteur.Id.Value != actorId)
            return "Seul le Porteur en vie peut utiliser Contre-garde.";
        if (Status != CombatStatus.Active || ActiveCombatantId != actorId || TurnStateOf(actorId).HasActed)
            return "Le Porteur n’a pas la main.";
        if (NextActionRestrictedToBasicAttack)
            return "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible.";
        if (string.Equals(ForgottenSkillKey, CounterGuardSkillKey, StringComparison.OrdinalIgnoreCase))
            return "Loi de l’Oubli Partiel : compétence oubliée pour cet étage.";
        return _allies.Any(ally => ally.Id.Value != actorId && !ally.IsDefeated)
            ? null : "Aucun autre allié en vie à protéger.";
    }

    public Combatant ArmCounterGuard(Guid actorId)
    {
        if (CounterGuardUnavailableReason(actorId) is { } reason)
            throw new DomainException(reason);

        var porteur = CounterGuardPorteur!;
        MarkActiveCombatantActed();
        CounterGuardProtectorId = actorId;
        return porteur;
    }

    /// <summary>Area eligibility is authored, not inferred from the number of survivors on a rank.</summary>
    public static bool IsCounterGuardInterceptable(CombatantSkill skill) =>
        string.Equals(skill.Category, "Physical", StringComparison.OrdinalIgnoreCase)
        && string.Equals(skill.TargetingType, "SingleEnemy", StringComparison.Ordinal)
        && skill.TacticalAreaShape == TacticalAreaShape.Single;

    /// <summary>Use the authored attack mode or range, never the combatants' actual ranks.</summary>
    public static bool IsCounterGuardMelee(CombatantSkill skill) =>
        !skill.Tags.Contains("ranged", StringComparer.OrdinalIgnoreCase)
        && (skill.Tags.Contains("melee", StringComparer.OrdinalIgnoreCase) || skill.TacticalRange <= 1);

    /// <summary>Only the direct-hit resolver may consume this stance, after a confirmed hit roll.</summary>
    public Combatant? TryInterceptCounterGuardHit(Combatant actor, Combatant intendedTarget, CombatantSkill skill)
    {
        if (Status != CombatStatus.Active || CounterGuardProtectorId is not { } protectorId
            || !_enemies.Contains(actor) || actor.IsDefeated
            || !_allies.Contains(intendedTarget) || intendedTarget.IsDefeated
            || protectorId == intendedTarget.Id.Value || !IsCounterGuardInterceptable(skill)
            || CounterGuardPorteur is not { IsDefeated: false } protector || protector.Id.Value != protectorId)
            return null;

        CounterGuardProtectorId = null;
        return protector;
    }
}
