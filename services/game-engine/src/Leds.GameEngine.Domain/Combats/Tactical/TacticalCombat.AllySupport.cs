using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public sealed record Interception(Guid ProtectedId, Guid ProtectorId);

    public bool AllySupportGranted { get; private set; }
    public bool AllySupportUsed { get; private set; }
    public Interception? ActiveInterception { get; private set; }

    public Combatant? AllySupportProtectorFor(Combatant target)
    {
        if (!_allies.Contains(target) || target.IsDefeated) return null;
        return _allies
            .Where(other => !other.IsDefeated && RankOf(other) < RankOf(target))
            .OrderBy(RankOf)
            .ThenBy(other => PositionOf(other.Id.Value).Slot)
            .FirstOrDefault();
    }

    public string? AllySupportUnavailableReason(Guid actorId)
    {
        if (!AllySupportGranted) return "Aucun soutien n’a été obtenu pendant cette traversée.";
        if (AllySupportUsed) return "La Gardienne est déjà intervenue dans ce combat.";
        if (Status != CombatStatus.Active || ActiveCombatantId != actorId
            || !_allies.Any(ally => ally.Id.Value == actorId && !ally.IsDefeated)
            || TurnStateOf(actorId).HasActed)
            return "Ce combattant n’a plus la main.";
        if (NextActionRestrictedToBasicAttack)
            return "Loi de l’Éloge Funèbre : seule l’attaque de base est disponible.";
        return _allies.Any(ally => AllySupportProtectorFor(ally) is not null)
            ? null : "Aucune cible n’a un allié en vie à un rang devant elle.";
    }

    public Interception CallAllySupport(Guid actorId, Guid targetId)
    {
        if (AllySupportUnavailableReason(actorId) is { } reason)
            throw new DomainException(reason);

        var target = _allies.FirstOrDefault(ally => ally.Id.Value == targetId);
        var protector = target is not null ? AllySupportProtectorFor(target) : null;
        if (protector is null)
            throw new DomainException("Ce personnage n’a aucun allié en vie à un rang devant lui.");

        AllySupportUsed = true;
        var protection = new Interception(targetId, protector.Id.Value);
        ActiveInterception = protection;
        MarkActiveCombatantActed();
        return protection;
    }

    /// <summary>Called only for direct enemy physical damage once an attack has landed.</summary>
    public Combatant? RedirectPhysicalHit(Combatant target)
    {
        if (ActiveInterception?.ProtectedId != target.Id.Value)
            return null;

        var protector = _allies.FirstOrDefault(ally =>
            ally.Id.Value == ActiveInterception.ProtectorId && !ally.IsDefeated);
        ActiveInterception = null;
        return protector is not null && RankOf(protector) < RankOf(target) ? protector : null;
    }
}
