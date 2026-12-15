using Leds.GameEngine.Application.Catalog.Contracts;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Application.PalaceLaws;

/// <summary>
/// Ambient promulgation ("irréfusabilité" — Compendium des Lois du Palais): draws and applies
/// one compatible Palace Law for each normal room entry. Prefer a different law from the
/// previous room when there is a compatible alternative.
/// </summary>
public interface IAmbientPalaceLawPromulgator
{
    Task PromulgateForRoomTransitionAsync(
        Run run,
        Room nextRoom,
        CancellationToken cancellationToken = default);

    Task PromulgateForRoomTransitionAsync(
        Run run,
        Room nextRoom,
        IReadOnlySet<string> previousRoomLawKeys,
        CancellationToken cancellationToken = default);
}

public sealed class AmbientPalaceLawPromulgator : IAmbientPalaceLawPromulgator
{
    // Fixed rarity-tier table from the Compendium des Lois du Palais.
    private static readonly (string Rarity, int Weight)[] RarityTiers =
    [
        ("Commun", 38),
        ("Peu commun", 28),
        ("Rare", 20),
        ("Épique", 10),
        ("Légendaire", 4),
    ];

    private readonly ICatalogContentGateway _catalogContentGateway;
    private readonly DeterministicWeightedSelector _weightedSelector;

    public AmbientPalaceLawPromulgator(
        ICatalogContentGateway catalogContentGateway,
        DeterministicWeightedSelector weightedSelector)
    {
        _catalogContentGateway = catalogContentGateway;
        _weightedSelector = weightedSelector;
    }

    public static IReadOnlySet<string> CaptureDepartureKeys(Run run)
        => run.ActivePalaceLaws
            .Concat(run.SnapshotData?.ActivePalaceLaws ?? [])
            .Where(law => law.ExpiresAtRoomId == run.CurrentRoom.Id.Value && string.IsNullOrEmpty(law.RoomKey))
            .Select(law => law.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public Task PromulgateForRoomTransitionAsync(
        Run run,
        Room nextRoom,
        CancellationToken cancellationToken = default)
        => PromulgateForRoomTransitionAsync(run, nextRoom, new HashSet<string>(), cancellationToken);

    public async Task PromulgateForRoomTransitionAsync(
        Run run,
        Room nextRoom,
        IReadOnlySet<string> previousRoomLawKeys,
        CancellationToken cancellationToken = default)
    {
        // A controlled workshop encounter must not inherit random campaign rules.
        if (run.Mode != RunMode.Normal)
        {
            return;
        }

        var roomKey = nextRoom.CatalogBinding?.Key;
        var eligible = (await _catalogContentGateway.ListActivePalaceLawDefinitionsAsync(cancellationToken))
            .Where(law => !RetiredPalaceLaws.Contains(law.Key))
            .Where(law => law.MinDepth is null || run.CurrentDepth >= law.MinDepth)
            .Where(law => law.MaxDepth is null || run.CurrentDepth <= law.MaxDepth)
            .ToArray();

        // A named room's rule is an intrinsic property of that room, not a random draw.
        // It does not replace the room's ambient draw.
        if (!string.IsNullOrEmpty(roomKey))
        {
            foreach (var bound in eligible.Where(law =>
                         string.Equals(law.RoomKey, roomKey, StringComparison.OrdinalIgnoreCase)))
            {
                run.ActivatePalaceLaw(PalaceLawMapper.CreatePalaceLaw(bound));
            }
        }

        if (run.ActivePalaceLaws.Any(law => law.ExpiresAtRoomId == nextRoom.Id.Value
                && string.IsNullOrEmpty(law.RoomKey)))
        {
            return;
        }

        var activeLawKeys = run.ActivePalaceLaws.Select(law => law.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pool = eligible
            .Where(law => string.IsNullOrEmpty(law.RoomKey) && !activeLawKeys.Contains(law.Key))
            .ToList();

        if (run.ShouldForceCompliantPromulgation)
        {
            // Soupape: ≥3 active Sévère laws forces the next draw to Clémente/DoubleTranchant.
            pool = pool
                .Where(law => law.Polarity == PalaceLawPolarity.Clemente
                    || law.Polarity == PalaceLawPolarity.DoubleTranchant)
                .ToList();
        }

        var attempt = 0;
        // If every alternative conflicts, a valid repeat is better than a room without a law.
        _ = TryPromulgateFrom(pool.Where(law => !previousRoomLawKeys.Contains(law.Key)).ToList())
            || TryPromulgateFrom(pool.Where(law => previousRoomLawKeys.Contains(law.Key)).ToList());

        bool TryPromulgateFrom(List<PalaceLawDefinitionSnapshot> candidates)
        {
            while (candidates.Count > 0)
            {
                var drawn = DrawOne(run, nextRoom.Id.Value, candidates, attempt++);
                if (drawn is null)
                {
                    return false;
                }

                if (run.PromulgateLaw(PalaceLawMapper.CreatePalaceLaw(drawn)))
                {
                    return true;
                }

                // Rejected by the majeure-exclusivity or exclusion-pairs rule.
                candidates.Remove(drawn);
            }

            return false;
        }
    }

    private PalaceLawDefinitionSnapshot? DrawOne(
        Run run,
        Guid nodeId,
        IReadOnlyList<PalaceLawDefinitionSnapshot> pool,
        int attempt)
    {
        var tierContext = BuildContext(run, nodeId, $"RarityTier:{attempt}");
        var tierCandidates = RarityTiers
            .Select(tier => new SelectionCandidate(tier.Rarity, tier.Weight))
            .ToArray();

        var tierResult = _weightedSelector.Select(tierContext, tierCandidates);
        var drawnTier = tierResult.Selected.Count > 0 ? tierResult.Selected.Single().Key : null;

        var lawsInTier = drawnTier is null
            ? []
            : pool.Where(law => law.Rarity == drawnTier).ToList();

        // A tier with no eligible law (such as early in a run) falls back to the eligible pool.
        var eligible = lawsInTier.Count > 0 ? lawsInTier : pool;

        var lawContext = BuildContext(run, nodeId, $"Law:{attempt}");
        var lawCandidates = eligible
            .Select(law => new SelectionCandidate(law.Key, law.BaseWeight <= 0 ? 1 : law.BaseWeight))
            .ToArray();

        var lawResult = _weightedSelector.Select(lawContext, lawCandidates);
        if (lawResult.Selected.Count == 0)
        {
            return null;
        }

        var selectedKey = lawResult.Selected.Single().Key;
        return eligible.FirstOrDefault(law => law.Key == selectedKey);
    }

    private static SelectionContext BuildContext(Run run, Guid nodeId, string purpose)
        => new(run.Id.Value, nodeId, nodeId, $"{run.Seed}:{purpose}", "PalaceLawPromulgation", purpose);
}
