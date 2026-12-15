namespace Leds.GameEngine.Domain.Npcs;

/// <summary>
/// Per-NPC dialogue progress, flags and memories carried by a run.
/// </summary>
public sealed class NpcRelationship
{
    private readonly HashSet<string> _flags;
    private readonly Dictionary<RelationshipAxis, int> _axisScores;
    private readonly List<NpcMemoryEntry> _memories;

    private NpcRelationship(
        string npcKey,
        HashSet<string> flags,
        int timesMet,
        string? currentDialogueNodeKey,
        Dictionary<RelationshipAxis, int> axisScores,
        List<NpcMemoryEntry> memories)
    {
        NpcKey = npcKey;
        _flags = flags;
        TimesMet = timesMet;
        CurrentDialogueNodeKey = currentDialogueNodeKey;
        _axisScores = axisScores;
        _memories = memories;
    }

    public string NpcKey { get; }



    public IReadOnlyCollection<string> Flags => _flags;

    public int TimesMet { get; private set; }

    public string? CurrentDialogueNodeKey { get; private set; }

    /// <summary>Every axis this relationship has a non-zero score on. Axes never explicitly
    /// adjusted read as 0 via <see cref="GetAxisScore"/> without needing an entry here.</summary>
    public IReadOnlyDictionary<RelationshipAxis, int> AxisScores => _axisScores;

    /// <summary>What this specific NPC remembers — see <see cref="NpcMemoryEntry"/>.</summary>
    public IReadOnlyCollection<NpcMemoryEntry> Memories => _memories;


    public static NpcRelationship Begin(string npcKey, string? entryNodeKey)
    {
        return new NpcRelationship(
            npcKey,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            timesMet: 1,
            entryNodeKey,
            new Dictionary<RelationshipAxis, int>(),
            new List<NpcMemoryEntry>());
    }

    public static NpcRelationship Rehydrate(
        string npcKey,
        IEnumerable<string> flags,
        int timesMet,
        string? currentDialogueNodeKey,
        IReadOnlyDictionary<RelationshipAxis, int>? axisScores = null,
        IEnumerable<NpcMemoryEntry>? memories = null)
    {
        return new NpcRelationship(
            npcKey,
            new HashSet<string>(flags, StringComparer.OrdinalIgnoreCase),
            timesMet,
            currentDialogueNodeKey,
            axisScores is null ? new Dictionary<RelationshipAxis, int>() : new Dictionary<RelationshipAxis, int>(axisScores),
            memories?.ToList() ?? new List<NpcMemoryEntry>());
    }

    // Elise’s disposition does not decrease.
    private const string NeverDecreasingNpcKey = "npc.elise";

    private bool IsExemptFromDecrease(int delta) =>
        delta < 0 && string.Equals(NpcKey, NeverDecreasingNpcKey, StringComparison.OrdinalIgnoreCase);


    public int GetAxisScore(RelationshipAxis axis) => _axisScores.TryGetValue(axis, out var score) ? score : 0;

    public void AdjustAxisScore(RelationshipAxis axis, int delta)
    {
        if (IsExemptFromDecrease(delta))
        {
            return;
        }

        _axisScores[axis] = GetAxisScore(axis) + delta;
    }

    /// <summary>Records something this NPC now remembers. Multiple entries for the same
    /// knowledge key are allowed — e.g. the NPC first observed one thing and was later told a
    /// contradicting version — content-authoring decides whether that's meaningful.</summary>
    public void Remember(NpcMemoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _memories.Add(entry);
    }

    /// <summary>Prunes every memory of the given scope — call at the matching lifecycle boundary
    /// (conversation end, room exit, run end; see <see cref="MemoryScope"/>'s own remarks).</summary>
    public void ForgetScope(MemoryScope scope) => _memories.RemoveAll(m => m.Scope == scope);

    public void SetFlag(string flag)
    {
        if (!string.IsNullOrWhiteSpace(flag))
        {
            _flags.Add(flag);
        }
    }

    public bool HasFlag(string flag) => _flags.Contains(flag);

    public void AdvanceTo(string? nodeKey) => CurrentDialogueNodeKey = nodeKey;

    public void RegisterNewMeeting()
    {
        TimesMet++;
    }

}
