namespace Leds.Player.Domain.Players;

public sealed record PalaceRelationshipFact(string NpcKey, string Choice, DateTimeOffset? OccurredAtUtc, Guid RunId,
    string Source = "recorded", DateTimeOffset? SourceRunStartedAtUtc = null);

/// <summary>Immutable account facts stored in the existing permanent-unlock ledger.</summary>
public static class ServantRelationshipHistory
{
    public const string UnlockType = "PalaceRelationship";
    public const string HistoricalUnlockType = "PalaceRelationshipHistorical";
    private const string Prefix = "relationship.servant.";

    public static string BuildKey(Guid runId, string choice) => $"{Prefix}{choice}.{runId:N}";

    public static IReadOnlyCollection<PalaceRelationshipFact> Read(PlayerProfile profile)
        => profile.PermanentUnlocks
            .Where(item => IsRelationship(item) && item.SourceRunId.HasValue)
            .Select(item => ReadFact(item.SourceRunId!.Value, item.UnlockKey, item.UnlockedAtUtc,
                item.UnlockType == HistoricalUnlockType))
            .OfType<PalaceRelationshipFact>().OrderBy(fact => fact.OccurredAtUtc ?? fact.SourceRunStartedAtUtc)
            .ThenBy(fact => fact.RunId).ThenBy(fact => fact.Choice, StringComparer.Ordinal).ToArray();

    public static bool IsRelationship(PlayerPermanentUnlock item) => item.UnlockType is UnlockType or HistoricalUnlockType;

    private static PalaceRelationshipFact? ReadFact(Guid runId, string key, DateTimeOffset chronology, bool historical)
    {
        var choice = key == BuildKey(runId, "help") ? "help" : key == BuildKey(runId, "report") ? "report" : null;
        return choice is null ? null : historical
            ? new("servant", choice, OccurredAtUtc: null, runId, "historical", SourceRunStartedAtUtc: chronology)
            : new("servant", choice, chronology, runId);
    }
}
