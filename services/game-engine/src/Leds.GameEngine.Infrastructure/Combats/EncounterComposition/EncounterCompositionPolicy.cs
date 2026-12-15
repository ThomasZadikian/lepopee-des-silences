using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Infrastructure.Combats.EncounterComposition;

public sealed class EncounterCompositionPolicy : IEncounterCompositionPolicy
{
    /// <summary>
    /// Nombre maximum d'ennemis engagés simultanément (SFD v2, §5). Passé de 5 à 7 pour
    /// diversifier la composition des combats : plus d'adversaires, chacun individuellement
    /// moins puissant (voir <c>CombatEncounterDraftGenerator.GroupSizeStatMultiplier</c>), plutôt
    /// qu'une poignée d'ennemis surdimensionnés.
    /// </summary>
    /// <remarks>
    /// Plafond commun aux deux systèmes de combat. La SFD envisageait de le rendre dépendant du
    /// mode — l'ATB restant à un chiffre plus bas — mais ce plafond est appliqué à la composition
    /// de la rencontre, en amont du combat, donc avant que le mode n'entre en jeu. Le rendre
    /// dépendant du moteur obligerait à faire descendre ce détail jusque dans la
    /// génération de brouillon, pour une différence d'un ennemi au seul palier Fatal.
    /// // BALANCE KNOB
    /// </remarks>
    private const int MaxEnemiesPerEncounter = 7;

    // BALANCE KNOB — relevé pour donner du budget aux effectifs plus nombreux introduits par
    // MaxEnemiesPerEncounter/GetMaxEnemiesForEarlyRun ci-dessous ; sans cette hausse, le plafond
    // de compte n'aurait aucun effet réel puisque le budget resterait le facteur limitant.
    private static readonly IReadOnlyDictionary<int, int> BaseBudgetByRiskLevel = new Dictionary<int, int>
    {
        [1] = 2,
        [2] = 4,
        [3] = 6,
        [4] = 8,
        [5] = 11,
    };

    public EncounterCompositionResult Compose(EncounterCompositionContext context)
    {
        if (context.AvailableEnemies.Count == 0)
        {
            throw new DomainException("No compatible enemy definitions were found for encounter composition.");
        }

        if (context.EncounterType is "Elite" or "Rare")
            context = context with { EncounterType = "Combat" };

        if (context.InfiniteWayRoll is { } roll && context.EncounterType == "Combat")
            return ComposeInfiniteWay(context, roll);

        context = context with { AvailableEnemies = context.AvailableEnemies
            .Where(enemy => enemy.Key != TacticalCombat.ButlerKey).ToArray() };
        if (context.RiskLevel < 1 || context.RiskLevel > 5)
        {
            throw new DomainException($"Invalid risk level: {context.RiskLevel}. Risk level must be between 1 and 5.");
        }

        var knownTypes = new[] { "Combat", "RoomBoss", "FinalBoss" };
        if (!knownTypes.Contains(context.EncounterType, StringComparer.OrdinalIgnoreCase))
        {
            throw new DomainException($"Unknown encounter type: {context.EncounterType}.");
        }

        var budget = CalculateBudget(context);

        var eligible = FilterEligibleEnemies(context);

        if (eligible.Count == 0)
        {
            throw new DomainException("No compatible enemy definitions were found for encounter composition.");
        }

        var selected = context.EncounterType switch
        {
            "Combat" => SelectCombatEnemies(eligible, budget, context),
            "RoomBoss" => SelectRoomBossEnemies(eligible),
            "FinalBoss" => SelectRoomBossEnemies(eligible),
            _ => SelectCombatEnemies(eligible, budget, context),
        };

        // Plafond dur : jamais plus de MaxEnemiesPerEncounter combattants adverses à la fois.
        if (selected.Count > MaxEnemiesPerEncounter)
        {
            selected = selected.Take(MaxEnemiesPerEncounter).ToList();
        }

        return new EncounterCompositionResult(
            DifficultyBudget: budget,
            EnemyCount: selected.Count,
            SelectedEnemies: selected);
    }

    private static EncounterCompositionResult ComposeInfiniteWay(
        EncounterCompositionContext context, InfiniteWayEncounterRoll roll)
    {
        var regular = context.AvailableEnemies
            .Where(enemy => !string.Equals(enemy.Archetype, "Boss", StringComparison.OrdinalIgnoreCase)
                && !enemy.Tags.Contains("boss", StringComparer.OrdinalIgnoreCase)
                && !enemy.Tags.Contains("training-dummy", StringComparer.OrdinalIgnoreCase))
            .ToArray();

        // Exact Bestiaire bindings take precedence over a coarse scaffold (e.g. Memory
        // shared by several different rooms). Only enemies WITHOUT links can be fallback.
        var residents = regular.Where(enemy => IsPreciselyBoundToRoom(enemy, context.RoomKey)).ToArray();
        if (context.IsHallButlerEncounter && residents.FirstOrDefault(e => e.Key == TacticalCombat.ButlerKey
                && e.Tags.Contains("hall-campaign", StringComparer.OrdinalIgnoreCase)) is { } butler
            && residents.FirstOrDefault(e => e.Key == TacticalCombat.PlateauDefinition) is { } server)
            return new EncounterCompositionResult(0, 3, [butler, server, server]);

        residents = residents.Where(e => e.Key != TacticalCombat.ButlerKey).ToArray();
        // A rebuilt Hall must not randomly reintroduce obsolete enemies from a
        // pre-reconstruction database. Nothing outside its authored pool is deleted.
        if (string.Equals(context.RoomKey, "room.halldentree", StringComparison.OrdinalIgnoreCase)
            && residents.Any(enemy => IsPublishedHallResident(enemy)
                && !enemy.Tags.Contains("unique-escort", StringComparer.OrdinalIgnoreCase)))
            residents = residents.Where(IsPublishedHallResident).ToArray();

        if (residents.Length == 0)
        {
            var unbound = regular.Where(enemy => enemy.BoundRoomKeys is not { Count: > 0 }).ToArray();
            residents = unbound.Where(enemy =>
                enemy.CompatibleRoomTypes.Contains(context.RoomType, StringComparer.OrdinalIgnoreCase)
                || enemy.CompatibleRoomTypes.Contains("Any", StringComparer.OrdinalIgnoreCase)).ToArray();

            // Some rooms (e.g. La faille) have neither an exact binding nor a
            // compatible local pool. Wandering echoes/neutral foes are safe across
            // rooms; a creature with any authored room restriction never is.
            if (residents.Length == 0)
                residents = unbound.Where(enemy =>
                    enemy.Tags.Contains("echos-d-emotions", StringComparer.OrdinalIgnoreCase)
                    || string.Equals(enemy.Registre, "neutral", StringComparison.OrdinalIgnoreCase)).ToArray();
        }

        if (residents.Length == 0)
            throw new DomainException("No compatible enemy definitions were found for encounter composition.");

        // Room bindings, not the old risk bands, define the campaign's bestiary.
        var pool = residents.OrderBy(enemy => enemy.Key, StringComparer.Ordinal).ToArray();

        const int stream = 3000;
        decimal Sample(int offset) =>
            DeterministicSampler.NextUnitInterval(roll.Seed, roll.RunId, roll.NodeId, stream + offset);

        // Roll the count independently of the catalog response order and the old
        // grid budget, including at the first floor. Enemies are weakened by the
        // existing per-group multiplier downstream.
        var count = 1 + Math.Min(2, (int)(Sample(0) * 3m));
        var candidates = pool.Select((enemy, index) => (Enemy: enemy, Order: Sample(index + 1)))
            .OrderBy(candidate => candidate.Order)
            .ThenBy(candidate => candidate.Enemy.Key, StringComparer.Ordinal)
            .Select(candidate => candidate.Enemy)
            .ToArray();

        // Prefer distinct creatures. Rooms with one or two defined residents can
        // still roll three opponents, reusing local definitions as separate instances.
        var selected = Enumerable.Range(0, count).Select(i => candidates[i % candidates.Length]).ToArray();
        const string uniqueEscort = "unique-escort";
        bool RequiresEscort(CatalogEnemyDefinition enemy) => enemy.Tags.Contains(uniqueEscort, StringComparer.OrdinalIgnoreCase);
        if (selected.Any(RequiresEscort))
        {
            var regularEscorts = candidates.Concat(residents.OrderBy(enemy => enemy.Key, StringComparer.Ordinal))
                .Where(e => !RequiresEscort(e)).DistinctBy(e => e.Key, StringComparer.OrdinalIgnoreCase).ToArray();
            if (regularEscorts.Length == 0)
                throw new DomainException("An escorted enemy needs at least one other compatible resident in this room.");
            if (count == 1)
                selected = [regularEscorts[0]];
            else
            {
                var unique = selected.First(RequiresEscort);
                var escortOrder = selected.Where(e => !RequiresEscort(e)).Concat(regularEscorts)
                    .DistinctBy(e => e.Key, StringComparer.OrdinalIgnoreCase).ToArray();
                selected = [unique, ..Enumerable.Range(0, count - 1).Select(i => escortOrder[i % escortOrder.Length])];
            }
        }
        return new EncounterCompositionResult(0, selected.Length, selected);
    }

    private static bool IsPublishedHallResident(CatalogEnemyDefinition enemy) => enemy.Key switch
    {
        "canon.enemy.porteur-plateau" or "canon.enemy.sentinelle-seuil" =>
            enemy.Tags.Contains("hall-campaign", StringComparer.OrdinalIgnoreCase),
        "canon.enemy.veilleur-tapis" => enemy.Tags.Contains("unique-escort", StringComparer.OrdinalIgnoreCase),
        _ => false,
    };

    private static int CalculateBudget(EncounterCompositionContext context)
    {
        var budget = BaseBudgetByRiskLevel.GetValueOrDefault(context.RiskLevel, 4);

        // Depth/RoomIndex is no longer a difficulty axis — risk tier alone drives budget now.

        // Palace Laws targeting Generation add +1 budget per active law, capped at +3.
        // This makes encounters progressively harder as more laws accumulate.
        if (context.ActivePalaceLaws is { Count: > 0 })
        {
            var generationLaws = context.ActivePalaceLaws
                .Count(law => law.Domains.Contains(PalaceLawDomain.Generation));

            budget += Math.Min(generationLaws, 3);
        }

        return budget;
    }

    private static List<CatalogEnemyDefinition> FilterEligibleEnemies(EncounterCompositionContext context)
    {
        return context.AvailableEnemies
            // The authored testing terrace uses only its own practice opponents, even when
            // a higher risk budget would ordinarily fill the roster with generic enemies.
            .Where(e => context.RoomKey != "room.developer-island.hub" || IsPreciselyBoundToRoom(e, context.RoomKey))
            .Where(e => e.MinRiskLevel <= context.RiskLevel && context.RiskLevel <= e.MaxRiskLevel)
            .Where(e => IsBoundRoomCompatible(e, context.RoomKey))
            // A creature precisely bound to this room (Bestiaire) is that room's resident and
            // must win the pick over unrestricted/legacy filler competing for the same slot —
            // otherwise an unbound enemy with a cheaper archetype or an earlier Key deterministically
            // (see the "Determinism" tests below) shadows it forever, in every room, for every run.
            .OrderBy(e => IsPreciselyBoundToRoom(e, context.RoomKey) ? 0 : 1)
            .ThenBy(e => GetEncounterCost(e))
            .ThenByDescending(e => e.BaseDifficulty)
            .ThenBy(e => e.Key, StringComparer.Ordinal)
            .ToList();
    }

    // A Bestiaire creature bound to specific rooms (BoundRoomKeys non-empty) is only
    // eligible in one of those precise rooms — additive to, and stricter than, the
    // coarse RoomType match already applied upstream (ListCompatibleEnemyDefinitionsAsync).
    // A creature with no BoundRoomKeys is unrestricted (mirrors NpcEncounterSelector's
    // IsBoundRoomCompatible for NPCs).
    private static bool IsBoundRoomCompatible(CatalogEnemyDefinition enemy, string? roomKey)
    {
        if (enemy.BoundRoomKeys is not { Count: > 0 })
            return true;

        return roomKey is not null && enemy.BoundRoomKeys.Contains(roomKey, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPreciselyBoundToRoom(CatalogEnemyDefinition enemy, string? roomKey)
    {
        return enemy.BoundRoomKeys is { Count: > 0 }
            && roomKey is not null
            && enemy.BoundRoomKeys.Contains(roomKey, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyCollection<CatalogEnemyDefinition> SelectCombatEnemies(
        List<CatalogEnemyDefinition> eligible, int budget, EncounterCompositionContext context)
    {
        // Early-run balance: limit enemy count at low depth/risk
        var maxEnemies = GetMaxEnemiesForEarlyRun(context);

        var selected = new List<CatalogEnemyDefinition>();
        var remainingBudget = budget;

        foreach (var enemy in eligible)
        {
            if (selected.Count >= maxEnemies)
            {
                break;
            }

            var cost = GetEncounterCost(enemy);
            if (cost <= remainingBudget)
            {
                selected.Add(enemy);
                remainingBudget -= cost;
            }
        }

        if (selected.Count == 0)
        {
            selected.Add(eligible[0]);
        }

        return selected;
    }

    /// <summary>
    /// Limits enemy count based purely on risk tier — depth no longer plays into this
    /// (risk tier is the sole difficulty axis; depth is now purely structural).
    /// </summary>
    /// <remarks>
    /// Paliers 3 et 4 relevés (3→4, 4→5) pour la diversification de composition : plus
    /// d'ennemis peuvent apparaître dès le milieu de la fourchette de risque, chacun
    /// individuellement affaibli par <c>CombatEncounterDraftGenerator.GroupSizeStatMultiplier</c>.
    /// </remarks>
    private static int GetMaxEnemiesForEarlyRun(EncounterCompositionContext context)
    {
        // Risque faible (Calme/Tendu) : 2 ennemis au plus, inchangé — un combat d'entrée de jeu
        // ne doit pas se diversifier au prix de la lisibilité.
        if (context.RiskLevel <= 2)
            return 2;

        // Risque moyen (Dangereux) : 4
        if (context.RiskLevel <= 3)
            return 4;

        // Risque élevé (Périlleux) : 5
        if (context.RiskLevel <= 4)
            return 5;

        // Fatal : le plafond plein (7). C'est le seul palier qui peut submerger une équipe de
        // quatre en nombre — la contrepartie du pari que représente « provoquer le destin ».
        return MaxEnemiesPerEncounter;
    }

    private static IReadOnlyCollection<CatalogEnemyDefinition> SelectRoomBossEnemies(
        List<CatalogEnemyDefinition> eligible)
    {
        var boss = eligible
            .OrderByDescending(e => e.BaseDifficulty)
            .ThenBy(e => e.Key, StringComparer.Ordinal)
            .First();

        return [boss];
    }

    private static int GetEncounterCost(CatalogEnemyDefinition enemy)
    {
        if (enemy.Menace is < 1 or > 10)
            throw new DomainException(
                $"Catalog enemy '{enemy.Key}' has invalid Menace '{enemy.Menace}'. Expected 1 to 10.");

        return enemy.Menace;
    }
}
