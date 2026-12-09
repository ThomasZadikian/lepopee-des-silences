using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>
/// La priorité de cible des ennemis, avant application des portées de chaque compétence.
/// </summary>
public static class TacticalEnemyAi
{
    /// <summary>Poids de la blessure : une proie déjà entamée attire. // BALANCE KNOB</summary>
    public const double WoundWeight = 0.6;

    /// <summary>Pénalité par rang d'éloignement. Départage sans dominer. // BALANCE KNOB</summary>
    public const double DistancePenalty = 0.02;

    /// <summary>
    /// Ce que le rôle d'une cible la rend désirable. Les soutiens en tête : les laisser vivre,
    /// c'est laisser le reste du groupe se relever indéfiniment.
    /// </summary>
    /// <remarks>// BALANCE KNOB</remarks>
    private static double RoleAppetiteFor(string archetype) => archetype.ToLowerInvariant() switch
    {
        "support" => 0.35,
        "skirmisher" => 0.25,
        "bruiser" => 0.10,
        "guard" => 0.0,
        _ => 0.15,
    };

    /// <summary>
    /// La cible que <paramref name="actorId"/> juge la plus intéressante, ou <c>null</c> si plus
    /// personne n'est debout en face.
    /// </summary>
    public static Combatant? ChooseTarget(TacticalCombat combat, Guid actorId)
    {
        ArgumentNullException.ThrowIfNull(combat);

        if (!combat.Enemies.Any(e => e.Id.Value == actorId))
            throw new DomainException($"Combatant '{actorId}' is not an enemy of this combat.");

        return combat.Allies
            .Where(a => !a.IsDefeated)
            .Select(a => new
            {
                Candidate = a,
                Score = ScoreTarget(
                    a,
                    combat.DistanceBetween(actorId, a.Id.Value),
                    combat.RiskTier),
            })
            .OrderByDescending(x => x.Score)
            // Départage stable : sans lui, deux cibles au même score dépendraient de l'ordre
            // d'énumération, et le même combat rejoué ne donnerait pas la même chose.
            .ThenBy(x => x.Candidate.DisplayName, StringComparer.Ordinal)
            .ThenBy(x => x.Candidate.Id.Value)
            .Select(x => x.Candidate)
            .FirstOrDefault();
    }

    private static double ScoreTarget(Combatant target, int distance, RiskTier riskTier)
    {
        var woundedness = target.MaxVitality <= 0
            ? 0
            : 1.0 - (target.CurrentVitality / (double)target.MaxVitality);

        var aggression = riskTier switch
        {
            RiskTier.Calme => 0.8,
            RiskTier.Tendu => 1.0,
            RiskTier.Dangereux or RiskTier.Perilleux => 1.2,
            RiskTier.Fatal => 1.4,
            _ => 1.0
        };
        return (woundedness * WoundWeight * aggression)
               + (RoleAppetiteFor(target.Archetype) * aggression)
               - (distance * DistancePenalty / aggression);
    }

}
