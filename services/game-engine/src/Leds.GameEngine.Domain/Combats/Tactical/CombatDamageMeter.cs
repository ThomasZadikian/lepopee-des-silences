namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Aggregated measurement, independent of UI playback and of damage calculation.</summary>
public sealed record DamageMeterEntry(
    Guid? SourceId,
    string SourceName,
    string Side,
    string? SkillKey,
    string SkillName,
    long Normal = 0,
    long Critical = 0,
    long Periodic = 0,
    long Guard = 0,
    long Hits = 0,
    long CriticalHits = 0,
    long PeriodicHits = 0,
    long Misses = 0,
    long Dodges = 0,
    long Immunities = 0);

public sealed record DamageMeterSnapshot(
    DateTime StartedAtUtc, DateTime ThroughUtc, bool Partial, IReadOnlyList<DamageMeterEntry> Entries);

public sealed class CombatDamageMeter(DateTime createdAtUtc)
{
    private readonly Dictionary<(Guid?, string?, string), DamageMeterEntry> _entries = new();

    public DateTime StartedAtUtc { get; private set; } = createdAtUtc;
    public DateTime ThroughUtc { get; private set; } = createdAtUtc;
    public bool Partial { get; private set; }

    public void Add(DamageMeterEntry sample)
    {
        var key = Key(sample);
        if (!_entries.TryGetValue(key, out var previous))
        {
            _entries.Add(key, sample);
            return;
        }

        _entries[key] = previous with
        {
            Normal = previous.Normal + sample.Normal,
            Critical = previous.Critical + sample.Critical,
            Periodic = previous.Periodic + sample.Periodic,
            Guard = previous.Guard + sample.Guard,
            Hits = previous.Hits + sample.Hits,
            CriticalHits = previous.CriticalHits + sample.CriticalHits,
            PeriodicHits = previous.PeriodicHits + sample.PeriodicHits,
            Misses = previous.Misses + sample.Misses,
            Dodges = previous.Dodges + sample.Dodges,
            Immunities = previous.Immunities + sample.Immunities,
        };
    }

    public void Advance(DateTime utc)
    {
        if (utc > ThroughUtc)
            ThroughUtc = utc;
    }

    public void MarkPartial() => Partial = true;

    public DamageMeterSnapshot Snapshot() => new(StartedAtUtc, ThroughUtc, Partial, [.. _entries.Values]);

    public void Restore(DamageMeterSnapshot? snapshot, DateTime savedAtUtc)
    {
        _entries.Clear();
        StartedAtUtc = snapshot?.StartedAtUtc ?? savedAtUtc;
        ThroughUtc = snapshot?.ThroughUtc ?? savedAtUtc;
        Partial = snapshot?.Partial ?? true;
        foreach (var entry in snapshot?.Entries ?? [])
            Add(entry);
    }

    private static (Guid?, string?, string) Key(DamageMeterEntry entry) => (entry.SourceId, entry.SkillKey, entry.SkillName);
}
