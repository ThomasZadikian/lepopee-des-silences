using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Dialogue;
using Leds.GameEngine.Domain.Knowledge;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Npcs;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    /// <summary>
    /// Base run-bag capacity (SFD "Système d'équipement et sac permanent" § 5) — raised by
    /// permanent backpacks equipped by the player, computed once at StartNew time and passed
    /// in like the other flattened starting stats (attack/defense/speed/focus).
    /// </summary>
    public const int DefaultRunItemCapacity = 6;

    /// <summary>
    /// Nombre maximum de personnages jouables engagés dans une run — le porteur et jusqu'à trois
    /// compagnons.
    /// </summary>
    /// <remarks>
    /// Le tactique en a besoin pour que le déploiement tienne sur une grille. Le roster permanent
    /// du joueur, lui, n'est pas plafonné :
    /// il peut recruter autant de compagnons qu'il veut, seuls les quatre premiers partent.
    /// </remarks>
    public const int MaxPartySize = 4;

    /// <summary>
    /// Minimum number of rooms that must pass between two uses of "Déni permanent" —
    /// see <see cref="CanUseLawDenial"/>.
    /// </summary>
    public const int LawDenialCooldownRooms = 10;

    /// <summary>
    /// Minimum number of rooms that must pass between two uses of "Calice infini" —
    /// see <see cref="CanUseCaliceInfini"/>.
    /// </summary>
    public const int CaliceInfiniCooldownRooms = 1;

    private readonly List<Room> _rooms = [];
    private readonly List<ActivePalaceLaw> _activePalaceLaws = [];
    private readonly List<string> _memoryFragments = [];
    private readonly List<RunJournalEntry> _journalEntries = [];
    private readonly List<RunItem> _runItems = [];
    private readonly List<RunModifier> _runModifiers = [];
    private readonly List<Guid> _suspendedSevereLawModifierIds = [];
    private Combats.Tactical.TacticalCombat? _activeTacticalCombat;
    private ActiveCurse? _activeCurse;
    private RunSnapshot? _roomSnapshot;
    private RunPlayerSnapshot? _playerSnapshot;
    private RunStatus? _preSuspendStatus;
    private readonly Dictionary<string, NpcRelationship> _npcRelationships = new(StringComparer.OrdinalIgnoreCase);
    private string? _activeNpcKey;
    private readonly Dictionary<string, KnowledgeEntry> _knowledgeEntries = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AmbientConversationState> _ambientConversationStates = new(StringComparer.OrdinalIgnoreCase);

    private sealed record RunSnapshot(
        int CurrentHp,
        int Attack,
        int Defense,
        int Speed,
        string[] MemoryFragments,
        ActivePalaceLaw[] ActivePalaceLaws,
        Guid[] RunItemIds,
        Guid[] RunModifierIds);

    public IReadOnlyCollection<ActivePalaceLaw> ActivePalaceLaws =>
    _activePalaceLaws.AsReadOnly();

    public IReadOnlyCollection<string> MemoryFragments =>
        _memoryFragments.AsReadOnly();

    /// <summary>
    /// Auto-written literary log of this run's events (item finds, combat outcomes), only ever
    /// populated when <see cref="JournalEnabled"/> is true. Append-only — unlike other run
    /// resources, it is deliberately NOT part of <see cref="RunSnapshot"/>/<see cref="ExitMidRoom"/>
    /// rollback: it is a historical record of what happened, not a piece of current state. Each
    /// entry is tagged with the room it happened in (SFD frontend "Carnet de bord" § 1 page = 1 room).
    /// </summary>
    public IReadOnlyCollection<RunJournalEntry> JournalEntries => _journalEntries.AsReadOnly();

    /// <summary>
    /// True when the player owns the "Carnet de bord" permanent item — computed once at
    /// <see cref="StartNew"/> time from the player's profile, like the other flattened starting
    /// stats/bonuses.
    /// </summary>
    public bool JournalEnabled { get; private set; }

    /// <summary>
    /// True when the player owns the "Déni permanent" permanent item — computed once at
    /// <see cref="StartNew"/> time from the player's profile, like <see cref="JournalEnabled"/>.
    /// </summary>
    public bool LawDenialEnabled { get; private set; }

    /// <summary>
    /// <see cref="CurrentRoomIndex"/> at which "Déni permanent" was last used this run, or
    /// <c>null</c> if never used. Gates <see cref="CanUseLawDenial"/> via <see cref="LawDenialCooldownRooms"/>.
    /// </summary>
    public int? LawDenialLastUsedRoomIndex { get; private set; }

    /// <summary>
    /// True when the player can currently revoke an active Palace Law with "Déni permanent":
    /// owns the item, and either never used it this run or has progressed at least
    /// <see cref="LawDenialCooldownRooms"/> rooms since the last use.
    /// </summary>
    public bool CanUseLawDenial =>
        LawDenialEnabled &&
        (LawDenialLastUsedRoomIndex is null || CurrentRoomIndex - LawDenialLastUsedRoomIndex.Value >= LawDenialCooldownRooms);

    /// <summary>
    /// True when the player owns the "Calice infini" permanent item — computed once at
    /// <see cref="StartNew"/> time from the player's profile, like <see cref="LawDenialEnabled"/>.
    /// </summary>
    public bool CaliceInfiniEnabled { get; private set; }

    /// <summary>
    /// <see cref="CurrentRoomIndex"/> at which "Calice infini" was last used this run, or
    /// <c>null</c> if never used. Gates <see cref="CanUseCaliceInfini"/> via <see cref="CaliceInfiniCooldownRooms"/>.
    /// </summary>
    public int? CaliceInfiniLastUsedRoomIndex { get; private set; }

    /// <summary>
    /// True when the player can currently use "Calice infini": owns the item, and either
    /// never used it this run or has progressed at least one room since the last use.
    /// </summary>
    public bool CanUseCaliceInfini =>
        CaliceInfiniEnabled &&
        (CaliceInfiniLastUsedRoomIndex is null || CurrentRoomIndex > CaliceInfiniLastUsedRoomIndex.Value);

    /// <summary>
    /// Number of rooms per "étage" (floor), used only by floor-scoped laws and modifiers.
    /// It has no effect on boss or Him'Lit encounter frequency.
    /// </summary>
    public const int FloorLengthInRooms = 10;

    /// <summary>
    /// Zero-based index of the current "étage" (floor) — the granularity used by the
    /// Compendium des Lois du Palais for "1 promulgation garantie par nouvel étage" and by
    /// <see cref="RunModifierDuration.UntilFloorEnds"/>.
    /// </summary>
    public int FloorIndex => CurrentRoomIndex / FloorLengthInRooms;

    /// <summary>
    /// <see cref="FloorIndex"/> at which a law was last promulgated (via a guaranteed
    /// new-floor draw or the 20%-per-room roll) — used by the caller to know whether this
    /// floor's guaranteed promulgation has already happened.
    /// </summary>
    public int? LastPromulgationFloorIndex { get; private set; }

    /// <summary>
    /// "Loi de l'Oubli Partiel" (law.oubli-partiel): the skill key forgotten for the
    /// rest of the floor, if the law is currently active. Picked once at promulgation
    /// time by <see cref="PickForgottenSkill"/> (not stored on the RunModifier itself —
    /// RunModifier.Value is a plain double, no string payload). Cleared by
    /// <see cref="ConsumeFloorEndModifiers"/> once the backing modifier expires.
    /// </summary>
    public string? ForgottenSkillKey { get; private set; }

    /// <summary>
    /// Number of currently active "Sévère" laws at or above which the Soupape rule kicks in.
    /// </summary>
    public const int SoupapeSevereThreshold = 3;

    /// <summary>
    /// The Soupape rule: true once <see cref="SoupapeSevereThreshold"/> or more active laws
    /// are <see cref="PalaceLawPolarity.Severe"/>. The CALLER — whoever draws the next law to
    /// promulgate — must then restrict that draw to <see cref="PalaceLawPolarity.Clemente"/> or
    /// <see cref="PalaceLawPolarity.DoubleTranchant"/> laws; <see cref="PromulgateLaw"/> itself
    /// receives an already-drawn law and does not re-roll.
    /// </summary>
    public bool ShouldForceCompliantPromulgation =>
        _activePalaceLaws.Count(law => law.Polarity == PalaceLawPolarity.Severe) >= SoupapeSevereThreshold;

    public IReadOnlyCollection<RunItem> RunItems =>
        _runItems.Where(item => !item.IsOnGround && !IsRunItemEquipped(item.Id)).ToArray();

    /// <summary>Items acquired in the run, including those being worn by the party.</summary>
    public IReadOnlyCollection<RunItem> OwnedRunItems =>
        _runItems.Where(item => !item.IsOnGround).ToArray();

    private bool IsRunItemEquipped(RunItemId id) =>
        PlayerSnapshot?.Characters.Any(character =>
            character.EquipmentLoadout.Any(item => item.RunItemId == id.Value)) == true;

    public IReadOnlyCollection<RunItem> GroundItems
    {
        get
        {
            var reserved = GetSpatialMerchantIntent()?.ReservedItemId;
            return _runItems.Where(item => item.IsOnGround && item.Id != reserved).ToArray();
        }
    }

    /// <summary>Persistence-only view containing inventory and room-local ground loot.</summary>
    public IReadOnlyCollection<RunItem> PersistedRunItems => _runItems.AsReadOnly();

    public int RunItemCapacity { get; }

    /// <summary>
    /// All run modifiers — both active and already-consumed.
    /// Filter by <see cref="RunModifier.IsConsumed"/> as needed.
    /// </summary>
    public IReadOnlyCollection<RunModifier> RunModifiers => _runModifiers.AsReadOnly();

    /// <summary>
    /// Ids of the Sévère-law modifiers currently paused by "Loi du Répit" (law.repit)'s
    /// ACCALMIE — see <see cref="SuspendActiveSevereLawModifiers"/>. Persisted so the
    /// suspension survives across command calls; resumed in <see cref="MoveToNextRoom"/>
    /// (leaving the room) and <see cref="ExitMidRoom"/> (rolling back to before it started).
    /// </summary>
    public IReadOnlyCollection<Guid> SuspendedSevereLawModifierIds => _suspendedSevereLawModifierIds.AsReadOnly();

    private Run(
        RunId id,
        Guid playerId,
        string seed,
        string generatorVersion,
        string markovMatrixVersion,
        RunStatus status,
        Room initialRoom,
        DateTimeOffset startedAt,
        int maxHp,
        int currentHp,
        int attack,
        int defense,
        int speed,
        int focus,
        int currentRoomIndex = 0,
        CombatId? activeCombatId = null,
        RewardOfferId? pendingRewardOfferId = null,
        int runItemCapacity = DefaultRunItemCapacity,
        IReadOnlyDictionary<string, int>? typedDamageReductions = null,
        int hitChanceBonusPercent = 0,
        int dotDurationReductionPercent = 0,
        int dotDamageReductionPercent = 0,
        int dotDamageBonusPercent = 0,
        int magicDamageBonusPercent = 0,
        int magicDamageReductionPercent = 0,
        int criticalChanceBonusPercent = 0,
        int guardBonusPercent = 0,
        bool journalEnabled = false,
        bool lawDenialEnabled = false,
        int? lawDenialLastUsedRoomIndex = null,
        bool himLitProtectionEnabled = false,
        int healingBonusPercent = 0,
        bool caliceInfiniEnabled = false,
        int? caliceInfiniLastUsedRoomIndex = null,
        int magicAttack = 0,
        int magicDefense = 0,
        int? lastPromulgationFloorIndex = null,
        string? forgottenSkillKey = null,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        RunOutcome? outcome = null,
        long revision = 0,
        TechnicalRecoveryState technicalRecoveryState = TechnicalRecoveryState.None,
        RunMode mode = RunMode.Normal,
        ExplorationMode explorationMode = default)
    {
        Id = id;
        PlayerId = playerId;
        Seed = seed;
        GeneratorVersion = generatorVersion;
        MarkovMatrixVersion = markovMatrixVersion;
        Status = status;
        Outcome = outcome;
        Revision = revision;
        TechnicalRecoveryState = technicalRecoveryState;
        Mode = mode;
        if (!Enum.IsDefined(explorationMode))
            throw new DomainException("Unknown run exploration mode.");
        ExplorationMode = explorationMode;
        CurrentRoomId = initialRoom.Id;
        StartedAt = startedAt;
        MaxHp = maxHp;
        CurrentHp = currentHp;
        Attack = attack;
        Defense = defense;
        Speed = speed;
        Focus = focus;
        MagicAttack = magicAttack;
        MagicDefense = magicDefense;
        CurrentRoomIndex = currentRoomIndex;
        ActiveCombatId = activeCombatId;
        PendingRewardOfferId = pendingRewardOfferId;
        RunItemCapacity = runItemCapacity;
        TypedDamageReductions = typedDamageReductions ?? new Dictionary<string, int>();
        HitChanceBonusPercent = hitChanceBonusPercent;
        DotDurationReductionPercent = dotDurationReductionPercent;
        DotDamageReductionPercent = dotDamageReductionPercent;
        DotDamageBonusPercent = dotDamageBonusPercent;
        MagicDamageBonusPercent = magicDamageBonusPercent;
        MagicDamageReductionPercent = magicDamageReductionPercent;
        CriticalChanceBonusPercent = criticalChanceBonusPercent;
        GuardBonusPercent = guardBonusPercent;
        JournalEnabled = journalEnabled;
        LawDenialEnabled = lawDenialEnabled;
        LawDenialLastUsedRoomIndex = lawDenialLastUsedRoomIndex;
        HimLitProtectionEnabled = himLitProtectionEnabled;
        HealingBonusPercent = healingBonusPercent;
        CaliceInfiniEnabled = caliceInfiniEnabled;
        CaliceInfiniLastUsedRoomIndex = caliceInfiniLastUsedRoomIndex;
        LastPromulgationFloorIndex = lastPromulgationFloorIndex;
        ForgottenSkillKey = forgottenSkillKey;
        EmotionalAffinityMatrix = emotionalAffinityMatrix
            ?? throw new DomainException("A Catalog emotional affinity matrix snapshot is required.");

        if ((Status == RunStatus.Resolved) != Outcome.HasValue)
        {
            throw new DomainException(
                "A resolved run requires an outcome and an open run cannot have one.");
        }

        _rooms.Add(initialRoom);
    }

    public RunId Id { get; }

    public Guid PlayerId { get; }

    public RunMode Mode { get; }

    public ExplorationMode ExplorationMode { get; }

    public string Seed { get; }

    public string GeneratorVersion { get; }

    public string MarkovMatrixVersion { get; }

    public EmotionalAffinityMatrixSnapshot EmotionalAffinityMatrix { get; }

    public RunProgressionMode ProgressionMode { get; private set; } = RunProgressionMode.Standard;
    public StoryDifficulty? StoryDifficulty { get; private set; }
    public DifficultyLevel? DifficultyLevel { get; private set; }
    public StoryRunOverlay? StoryOverlay { get; private set; }

    public void ConfigureStoryRun(StoryRunOverlay overlay)
    {
        EnsureActive();
        ProgressionMode = RunProgressionMode.Story;
        StoryDifficulty = global::Leds.GameEngine.Domain.Runs.StoryDifficulty.Canonical;
        DifficultyLevel = null;
        StoryOverlay = overlay;
    }

    public void ConfigureDifficultyRun(DifficultyLevel difficultyLevel)
    {
        EnsureActive();
        ProgressionMode = RunProgressionMode.Standard;
        StoryDifficulty = null;
        DifficultyLevel = difficultyLevel;
        StoryOverlay = null;
    }

    public void RestoreProgressionMode(
        RunProgressionMode mode,
        StoryDifficulty? storyDifficulty,
        int? difficultyLevel,
        StoryRunOverlay? storyOverlay)
    {
        ProgressionMode = mode;
        StoryDifficulty = storyDifficulty;
        DifficultyLevel = difficultyLevel.HasValue
            ? global::Leds.GameEngine.Domain.Runs.DifficultyLevel.Create(difficultyLevel.Value)
            : null;
        StoryOverlay = storyOverlay;
    }

    public ContentVersionSet ContentVersions => new(
        GeneratorVersion,
        MarkovMatrixVersion,
        EmotionalAffinityMatrix.Version);

    public RunStatus Status { get; private set; }

    public RunOutcome? Outcome { get; private set; }

    public long Revision { get; private set; }

    public TechnicalRecoveryState TechnicalRecoveryState { get; private set; }

    public bool IsResolved => Status == RunStatus.Resolved;

    public void AcceptPersistedRevision(long revision)
    {
        if (revision <= Revision)
            throw new DomainException("Persisted run revision must increase.");

        Revision = revision;
    }

    public RoomId CurrentRoomId { get; private set; }

    public CombatId? ActiveCombatId { get; private set; }

    public bool HasActiveCombat =>
        ActiveCombatId.HasValue || _activeTacticalCombat is not null;

    /// <summary>
    /// Projects every physical party member's current combat resources back to the durable run
    /// snapshot before the combat aggregate is released. Replaying the projection is idempotent.
    /// </summary>
    public void CapturePartyResources(IEnumerable<Combatant> allies)
    {
        if (PlayerSnapshot is null)
        {
            return;
        }

        var byCharacterId = PlayerSnapshot.Characters.ToDictionary(character => character.CharacterId);
        foreach (var ally in allies)
        {
            if (ally.CharacterInstanceId is not { } characterId
                || !byCharacterId.TryGetValue(characterId, out var character))
            {
                continue;
            }

            var (vitality, mana) = UnscaleCombatTalentResources(ally, character.TalentKeys.Count);
            character.UpdateCurrentResources(vitality, mana);
        }
    }

    public void SyncProtagonistCombatResources(Combatant protagonist)
    {
        var selection = PlayerSnapshot?.Characters.FirstOrDefault()?.TalentKeys.Count ?? 0;
        var (vitality, mana) = UnscaleCombatTalentResources(protagonist, selection);
        PlayerState.SyncFromCombat(vitality, protagonist.Guard, mana, 0);
    }

    private static (int Vitality, int Mana) UnscaleCombatTalentResources(Combatant actor, int points)
    {
        if (points == 0)
            return (actor.CurrentVitality, actor.Mana);

        var scale = 1m + points * CombatTalentProgression.StatPercentPerPoint / 100m;
        return (
            actor.CurrentVitality == 0 ? 0 : Math.Max(1, (int)Math.Round(actor.CurrentVitality / scale, MidpointRounding.AwayFromZero)),
            (int)Math.Round(actor.Mana / scale, MidpointRounding.AwayFromZero));
    }

    /// <summary>
    /// Le combat tactique en cours, le cas échéant. Renseigné par <see cref="StartTacticalCombat"/>.
    /// </summary>
    /// <remarks>
    /// L'emplacement tactique est le seul utilisé par le jeu. L'ancien agrégat est encore
    /// relu par la couche de persistance le temps que les données historiques soient purgées.
    /// </remarks>
    public Combats.Tactical.TacticalCombat? ActiveTacticalCombat => _activeTacticalCombat;

    public RewardOfferId? PendingRewardOfferId { get; private set; }

    public bool HasPendingRewardOffer => PendingRewardOfferId.HasValue;

    /// <summary>
    /// Nothing in progress: the run is <see cref="RunStatus.Active"/>, no active combat, no
    /// pending reward offer, and the current room is back in free exploration (not mid
    /// node-selection/resolution). No dependency on the room's boss anymore — it stopped
    /// gating anything (see <see cref="ConfirmRoomExit"/>). This is the rule for preserving and
    /// leaving a run cleanly through <see cref="SaveAndExit"/>; abandonment remains available as
    /// a destructive recovery action even while something is in progress.
    /// </summary>
    public bool IsAtSafePoint =>
        Status == RunStatus.Active
        && !HasActiveCombat
        && !HasPendingRewardOffer
        && CurrentRoom.State == RoomState.Active;

    /// <summary>
    /// The active curse applied to the run, if any.
    /// </summary>
    public ActiveCurse? ActiveCurse => _activeCurse;

    /// <summary>
    /// Immutable player snapshot captured at run creation.
    /// Null only for runs created before data-model-0.1 migration.
    /// </summary>
    /// 
        // ── NPC encounters (npc-system-sfd-0.1) ──────────────────────────────────

    /// <summary>Key of the NPC currently being talked to, if any.</summary>
    public string? ActiveNpcKey => _activeNpcKey;

    /// <summary>All NPC relationships met during this run (L2 memory; L1 uses the active one).</summary>
    public IReadOnlyCollection<NpcRelationship> NpcRelationships =>
        _npcRelationships.Values.ToArray();

    public NpcRelationship? ActiveNpcRelationship =>
        _activeNpcKey is null ? null : GetNpcRelationship(_activeNpcKey);

    public NpcRelationship? GetNpcRelationship(string npcKey) =>
        _npcRelationships.TryGetValue(npcKey, out var relationship) ? relationship : null;

    /// <summary>
    /// Marks an NPC encounter active. A recurring NPC (already met) resumes its existing
    /// relationship and registers a new meeting; otherwise a fresh relationship begins.
    /// The active dialogue node is initialised lazily by the resolver from the NPC graph.
    /// </summary>
    public NpcRelationship BeginOrResumeNpcEncounter(string npcKey)
    {
        _activeNpcKey = npcKey;

        if (_npcRelationships.TryGetValue(npcKey, out var existing))
        {
            existing.RegisterNewMeeting();
            return existing;
        }

        var relationship = NpcRelationship.Begin(npcKey, entryNodeKey: null);
        _npcRelationships[npcKey] = relationship;
        return relationship;
    }

    public void EndNpcEncounter() => _activeNpcKey = null;

    /// <summary>Rehydration hook for persistence (Wave 5).</summary>
    public void RehydrateNpcRelationship(NpcRelationship relationship)
    {
        _npcRelationships[relationship.NpcKey] = relationship;
    }

    public const string ArtsStoryKnowledgeKey = "story.arts.introduced";
    public bool ArtsIntroduced => GetKnowledgeEntry(ArtsStoryKnowledgeKey)?.IsConfirmed == true;
    public void IntroduceArtsFromStory()
    {
        if(ArtsIntroduced)return;
        GetOrCreateKnowledgeEntry(ArtsStoryKnowledgeKey, KnowledgeCategory.Fact)
            .AddVersion(KnowledgeVersion.Create("introduced", MemoryProvenance.Confirmed));
    }

    public const string AnalyzedEnemyKnowledgePrefix = "bestiary.analyst.";
    public bool KnowsAnalyzedEnemy(string definitionKey) =>
        !string.IsNullOrWhiteSpace(definitionKey) && GetKnowledgeEntry(AnalyzedEnemyKnowledgePrefix + definitionKey)?.IsConfirmed == true;

    public void LearnAnalyzedEnemy(string definitionKey)
    {
        if (string.IsNullOrWhiteSpace(definitionKey) || KnowsAnalyzedEnemy(definitionKey)) return;
        GetOrCreateKnowledgeEntry(AnalyzedEnemyKnowledgePrefix + definitionKey, KnowledgeCategory.Fact)
            .AddVersion(KnowledgeVersion.Create(definitionKey, MemoryProvenance.Confirmed));
    }

    /// <summary>Every fact/person/place/event this run has learned — see <see cref="KnowledgeEntry"/>.</summary>
    public IReadOnlyCollection<KnowledgeEntry> KnowledgeEntries => _knowledgeEntries.Values.ToArray();

    public KnowledgeEntry? GetKnowledgeEntry(string key) =>
        _knowledgeEntries.TryGetValue(key, out var entry) ? entry : null;

    /// <summary>Returns the tracked entry for <paramref name="key"/>, creating it on first
    /// reference. A second call with a different <paramref name="category"/> than the one it was
    /// first created with is a content-authoring bug, not a runtime possibility to paper over.</summary>
    public KnowledgeEntry GetOrCreateKnowledgeEntry(string key, KnowledgeCategory category)
    {
        if (_knowledgeEntries.TryGetValue(key, out var existing))
        {
            if (existing.Category != category)
            {
                throw new DomainException(
                    $"Knowledge entry '{key}' was first created as {existing.Category}, cannot be referenced as {category}.");
            }

            return existing;
        }

        var entry = KnowledgeEntry.Create(key, category);
        _knowledgeEntries[key] = entry;
        return entry;
    }

    public void RehydrateKnowledgeEntry(KnowledgeEntry entry)
    {
        _knowledgeEntries[entry.Key] = entry;
    }

    /// <summary>Every ambient conversation this run has tracked cooldown/rotation for — see
    /// <see cref="AmbientConversationState"/>.</summary>
    public IReadOnlyCollection<AmbientConversationState> AmbientConversationStates => _ambientConversationStates.Values.ToArray();

    public AmbientConversationState GetOrCreateAmbientConversationState(string ambientConversationKey)
    {
        if (_ambientConversationStates.TryGetValue(ambientConversationKey, out var existing))
        {
            return existing;
        }

        var state = AmbientConversationState.Create(ambientConversationKey);
        _ambientConversationStates[ambientConversationKey] = state;
        return state;
    }

    public void RehydrateAmbientConversationState(AmbientConversationState state)
    {
        _ambientConversationStates[state.AmbientConversationKey] = state;
    }

    /// <summary>Rehydration hook for persistence (Wave 5).</summary>
    public void RehydrateActiveNpcKey(string? activeNpcKey)
    {
        _activeNpcKey = activeNpcKey;
    }
    public RunPlayerSnapshot? PlayerSnapshot => _playerSnapshot;

    /// <summary>
    /// Attaches a player snapshot to this run.
    /// Called once at run creation; will throw if already set.
    /// </summary>
    public void AttachPlayerSnapshot(RunPlayerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (_playerSnapshot is not null)
        {
            throw new DomainException("Player snapshot is already attached to this run.");
        }

        _playerSnapshot = snapshot;
    }

    public PlayerRuntimeState PlayerState { get; private set; } = null!;

    /// <summary>
    /// Replaces the protagonist's
    /// effective combat skills so the next combat casts with the current
    /// snapshot instead of the loadout frozen at StartRun.
    /// </summary>
    public void ReplacePlayerSkills(IReadOnlyCollection<PlayerRuntimeSkill> skills)
    {
        PlayerState.ReplaceSkills(skills);
    }

    /// <summary>
    /// Replaces the
    /// matching <see cref="RunCharacterSnapshot"/>'s effective combat skills.
    /// </summary>
    public void ReplaceCharacterSkills(Guid characterId, IReadOnlyCollection<RunCharacterSkillSnapshot> skills)
    {
        var character = PlayerSnapshot?.Characters.FirstOrDefault(c => c.CharacterId == characterId)
            ?? throw new DomainException($"Character '{characterId}' was not found in this run's player snapshot.");

        character.ReplaceSkills(skills);
    }

    public int MaxHp { get; private set; }

    public int CurrentHp { get; private set; }

    public int Attack { get; private set; }

    public int Defense { get; private set; }

    public int Speed { get; private set; }

    /// <summary>
    /// Character Focus stat (drives critical-hit chance in combat). Sourced from the
    /// main character at run start; can be raised mid-run by <see cref="ReplacePlayerStats"/>.
    /// </summary>
    public int Focus { get; private set; }

    public int MagicAttack { get; private set; }

    public int MagicDefense { get; private set; }

    /// <summary>
    /// Equipment resync: applies the protagonist's freshly-computed effective stats.
    /// MaxHp/CurrentHp are kept in sync with
    /// <see cref="PlayerState"/>'s vitality (the value combat actually reads) so the
    /// two representations don't drift.
    /// </summary>
    public void ReplacePlayerStats(
        int maxVitality,
        int maxMana,
        int charge,
        int attack,
        int defense,
        int speed,
        int focus,
        int magicAttack,
        int magicDefense,
        int guardBonusPercent)
    {
        PlayerState.ReplaceEffectiveStats(maxVitality, maxMana, charge);

        MaxHp = maxVitality;
        CurrentHp = PlayerState.CurrentVitality;
        Attack = attack;
        Defense = defense;
        Speed = speed;
        Focus = focus;
        MagicAttack = magicAttack;
        MagicDefense = magicDefense;
        GuardBonusPercent = guardBonusPercent;
    }

    /// <summary>
    /// Equipment resync for a companion (or the protagonist's own mirror entry,
    /// index 0): replaces the matching
    /// <see cref="RunCharacterSnapshot"/>'s stat block.
    /// </summary>
    public void ReplaceCharacterStats(
        Guid characterId,
        int maxVitality,
        int attackPower,
        int defense,
        int startingGuard,
        int speed,
        int initiative,
        int focus,
        int mana,
        int charge,
        int magicAttack,
        int magicDefense,
        int movement = 4,
        IReadOnlyCollection<string>? equippedItemKeys = null,
        IReadOnlyCollection<RunEquipmentAssignment>? equipmentLoadout = null)
    {
        var character = PlayerSnapshot?.Characters.FirstOrDefault(c => c.CharacterId == characterId)
            ?? throw new DomainException($"Character '{characterId}' was not found in this run's player snapshot.");

        character.StatBlock.ReplaceStats(
            maxVitality, attackPower, defense, startingGuard, speed,
            initiative, focus, mana, charge, magicAttack, magicDefense, movement);
        character.UpdateCurrentResources(character.CurrentVitality, character.CurrentMana);

        if (equippedItemKeys is not null)
            character.ReplaceEquippedItemKeys(equippedItemKeys);
        if (equipmentLoadout is not null)
            character.ReplaceEquipmentLoadout(equipmentLoadout);
    }

    public void ReplaceEquipmentCombatBonuses(
        IReadOnlyDictionary<string, int> typedDamageReductions, int hitChanceBonusPercent,
        int dotDurationReductionPercent, int dotDamageReductionPercent, int dotDamageBonusPercent,
        int magicDamageBonusPercent, int magicDamageReductionPercent, int criticalChanceBonusPercent,
        int healingBonusPercent)
    {
        TypedDamageReductions = typedDamageReductions;
        HitChanceBonusPercent = hitChanceBonusPercent;
        DotDurationReductionPercent = dotDurationReductionPercent;
        DotDamageReductionPercent = dotDamageReductionPercent;
        DotDamageBonusPercent = dotDamageBonusPercent;
        MagicDamageBonusPercent = magicDamageBonusPercent;
        MagicDamageReductionPercent = magicDamageReductionPercent;
        CriticalChanceBonusPercent = criticalChanceBonusPercent;
        HealingBonusPercent = healingBonusPercent;
    }

    /// <summary>
    /// Equipment-driven typed damage reductions (EmotionalType name -> percent 0-100),
    /// computed from the current equipment (SFD equipment §8).
    /// </summary>
    public IReadOnlyDictionary<string, int> TypedDamageReductions { get; private set; }

    /// <summary>
    /// Equipment-driven percentage points added to the protagonist's hit chance
    /// (e.g. Lunettes d'érudit: +10%). Computed from the current equipment.
    /// </summary>
    public int HitChanceBonusPercent { get; private set; }

    /// <summary>
    /// Equipment-driven percentage (0-100) by which incoming DamageOverTime effects
    /// have their duration/per-tick damage reduced (e.g. Main de Khasma).
    /// </summary>
    public int DotDurationReductionPercent { get; private set; }
    public int DotDamageReductionPercent { get; private set; }

    /// <summary>
    /// Equipment-driven percentage points added to the DAMAGE DEALT by the
    /// protagonist's DamageOverTime effects (e.g. l'Écrivain's Plume d'écrivain).
    /// Computed from the current equipment.
    /// </summary>
    public int DotDamageBonusPercent { get; private set; }

    /// <summary>
    /// Equipment-driven percentage points added to / subtracted from Magic-category
    /// skill damage (e.g. Pomenian's monocle). Computed once at run start, immutable
    /// for the run's lifetime, same as HitChanceBonusPercent.
    /// </summary>
    public int MagicDamageBonusPercent { get; private set; }
    public int MagicDamageReductionPercent { get; private set; }
    public int CriticalChanceBonusPercent { get; private set; }

    /// <summary>
    /// Computed once at run start from equipped items; can be raised mid-run by
    /// <see cref="ReplacePlayerStats"/> (equipment mid-run resync).
    /// </summary>
    public int GuardBonusPercent { get; private set; }

    /// <summary>
    /// True when the player owns Mina's legendary "Protection de Him'Lit" — computed once at
    /// <see cref="StartNew"/> time from the player's profile, like <see cref="JournalEnabled"/>.
    /// Drives both a tighter Him'Lit boss-room interval (room generation) and an innate combat
    /// debuff/buff bundle applied to the protagonist at combat start (see CombatFactory).
    /// </summary>
    public bool HimLitProtectionEnabled { get; }

    /// <summary>
    /// Equipment-driven percentage points added to ALL healing effects (skills, items,
    /// in and out of combat) — e.g. Majordome's legendary "La tasse du majordome": +15%.
    /// Computed from the current equipment.
    /// </summary>
    public int HealingBonusPercent { get; private set; }

    public DateTimeOffset StartedAt { get; }

    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>
    /// The timestamp at which the run was saved and exited by the player.
    /// Set when <see cref="SaveAndExit"/> is called.
    /// <c>null</c> when the run has never been suspended.
    /// </summary>
    public DateTimeOffset? SavedAt { get; private set; }

    /// <summary>
    /// Zero-based index of the current room in the infinite run sequence.
    /// Threshold is always index 0. Incremented by MoveToNextRoom (future).
    /// Display as <c>CurrentRoomIndex + 1</c> for player-facing "Salle N" labels.
    /// </summary>
    /// <remarks>
    /// Terminology guide:
    /// <list type="bullet">
    ///   <item><c>CurrentRoomIndex</c> — which room in the run (0, 1, 2 …)</item>
    ///   <item><c>Room.CurrentNodeDepth</c> — how far into the current RoomMap's rows</item>
    ///   <item><c>MapNode.Row</c> — a node's fixed position within the RoomMap layout</item>
    /// </list>
    /// Do not use <c>CurrentDepth</c> or <c>Room.Depth</c> to display room count to players.
    /// </remarks>
    public int CurrentRoomIndex { get; private set; }

    /// <summary>
    /// Depth of the current room within the run, derived from <see cref="Room.Depth"/>.
    /// Used internally for room-sequencing validation (e.g. <see cref="MoveToNextRoom"/>).
    /// Not intended as a player-facing room counter — use <see cref="CurrentRoomIndex"/> instead.
    /// </summary>
    public int CurrentDepth => CurrentRoom.Depth;

    public Room CurrentRoom => _rooms.Single(room => room.Id == CurrentRoomId);

    public IReadOnlyCollection<Room> Rooms => _rooms.AsReadOnly();

    public static Run StartNew(
        Guid playerId,
        string seed,
        string generatorVersion,
        string markovMatrixVersion,
        Room initialRoom,
        DateTimeOffset startedAt,
        int maxHp = 40,
        int currentHp = 40,
        int attack = 12,
        int defense = 6,
        int speed = 10,
        IReadOnlyCollection<PlayerRuntimeSkill>? playerSkills = null,
        int focus = 0,
        int mana = 0,
        int? maxMana = null,
        int charge = 0,
        int runItemCapacity = DefaultRunItemCapacity,
        IReadOnlyDictionary<string, int>? typedDamageReductions = null,
        int hitChanceBonusPercent = 0,
        int dotDurationReductionPercent = 0,
        int dotDamageReductionPercent = 0,
        int dotDamageBonusPercent = 0,
        int magicDamageBonusPercent = 0,
        int magicDamageReductionPercent = 0,
        int criticalChanceBonusPercent = 0,
        int guardBonusPercent = 0,
        bool journalEnabled = false,
        bool lawDenialEnabled = false,
        bool himLitProtectionEnabled = false,
        int healingBonusPercent = 0,
        bool caliceInfiniEnabled = false,
        int magicAttack = 0,
        int magicDefense = 0,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        RunMode mode = RunMode.Normal,
        ExplorationMode explorationMode = default)
    {
        ValidateStartIdentity(playerId, seed, generatorVersion, markovMatrixVersion);
        ValidateInitialRoom(initialRoom, explorationMode, mode);

        if (currentHp <= 0)
        {
            throw new DomainException("Current HP must be greater than 0.");
        }

        if (maxHp <= 0)
        {
            throw new DomainException("Max HP must be greater than 0.");
        }

        if (currentHp > maxHp)
        {
            throw new DomainException("Current HP cannot exceed max HP.");
        }

        if (attack <= 0)
        {
            throw new DomainException("Attack must be greater than 0.");
        }

        if (defense < 0)
        {
            throw new DomainException("Defense cannot be negative.");
        }

        if (speed <= 0)
        {
            throw new DomainException("Speed must be greater than 0.");
        }

        var run = new Run(
            RunId.New(),
            playerId,
            seed.Trim(),
            generatorVersion.Trim(),
            markovMatrixVersion.Trim(),
            RunStatus.Active,
            initialRoom,
            startedAt,
            maxHp,
            currentHp,
            attack,
            defense,
            speed,
            focus,
            runItemCapacity: runItemCapacity,
            typedDamageReductions: typedDamageReductions,
            hitChanceBonusPercent: hitChanceBonusPercent,
            dotDurationReductionPercent: dotDurationReductionPercent,
            dotDamageReductionPercent: dotDamageReductionPercent,
            dotDamageBonusPercent: dotDamageBonusPercent,
            magicDamageBonusPercent: magicDamageBonusPercent,
            magicDamageReductionPercent: magicDamageReductionPercent,
            criticalChanceBonusPercent: criticalChanceBonusPercent,
            guardBonusPercent: guardBonusPercent,
            journalEnabled: journalEnabled,
            lawDenialEnabled: lawDenialEnabled,
            himLitProtectionEnabled: himLitProtectionEnabled,
            healingBonusPercent: healingBonusPercent,
            caliceInfiniEnabled: caliceInfiniEnabled,
            magicAttack: magicAttack,
            magicDefense: magicDefense,
            emotionalAffinityMatrix: emotionalAffinityMatrix,
            mode: mode,
            explorationMode: explorationMode);

        run.PlayerState = PlayerRuntimeState.Create(
            maxVitality: maxHp,
            skills: playerSkills ?? CreateDefaultPlayerSkills(),
            currentVitality: currentHp,
            mana: mana,
            charge: charge,
            maxMana: maxMana);

        run._roomSnapshot = run.CreateSnapshot();

        return run;
    }

    private static void ValidateStartIdentity(
        Guid playerId,
        string seed,
        string generatorVersion,
        string markovMatrixVersion)
    {
        if (playerId == Guid.Empty)
        {
            throw new DomainException("Player id is required.");
        }

        if (string.IsNullOrWhiteSpace(seed))
        {
            throw new DomainException("Run seed is required.");
        }

        if (string.IsNullOrWhiteSpace(generatorVersion))
        {
            throw new DomainException("Generator version is required.");
        }

        if (string.IsNullOrWhiteSpace(markovMatrixVersion))
        {
            throw new DomainException("Markov matrix version is required.");
        }
    }

    private static void ValidateInitialRoom(Room initialRoom, ExplorationMode exploration, RunMode mode)
    {
        if (initialRoom.Depth != 0)
        {
            throw new DomainException("Initial room depth must be 0.");
        }

        if (initialRoom.CurrentNodeDepth != 0)
        {
            throw new DomainException("Initial room node depth must be 0.");
        }

        if (exploration == ExplorationMode.Spatial && initialRoom.IsEntranceHall && initialRoom.TotalNodeCount == 0)
            return;

        if (mode == RunMode.DeveloperSandbox && initialRoom.CatalogBinding?.Key == "room.developer-island.hub"
            && initialRoom.TotalNodeCount == 0)
            return;

        if (initialRoom.ContentNodeCount is < 1 or > 30)
        {
            throw new DomainException("A new run must start with a room containing between 1 and 30 nodes.");
        }
    }

    private static IReadOnlyCollection<PlayerRuntimeSkill> CreateDefaultPlayerSkills()
    {
        return
        [
            PlayerRuntimeSkill.Create(
                key: "skill.basic.strike",
                displayName: "Frappe",
                skillType: "Damage",
                targetingType: "SingleEnemy",
                effectType: "Damage",
                manaCost: 0,
                chargeCost: 0,
                basePower: 10,
                emotionalRegister: "Neutral"),
            PlayerRuntimeSkill.Create(
                key: "skill.basic.guard",
                displayName: "Garde",
                skillType: "Defense",
                targetingType: "Self",
                effectType: "Guard",
                manaCost: 0,
                chargeCost: 0,
                basePower: 5,
                emotionalRegister: "Neutral")
        ];
    }

    public void SelectNode(Guid nodeId)
    {
        EnsureActive();
        if (IsAtRoomEntrance && HasPendingRewardOffer)
            throw new DomainException("Ferme le Comptoir avant de choisir un chemin.");


        var id = new NodeId(nodeId);
        if (CurrentRoom.GetNode(id).EventType == NodeEventType.Exit)
            throw new DomainException("Utilise la sortie pour passer dans la pièce suivante.");
        CurrentRoom.SelectNode(id);
    }

    public const string HallExitGuardEnemyKey = "canon.enemy.himlit.weakened";

    public bool HasHallExitGuard => Mode == RunMode.Normal && GeneratorVersion == Room.InfiniteWayLayout
        && CurrentRoom.IsEntranceHall
        && !_rooms.Any(room => room.Id != CurrentRoomId && (room.IsPalier || (room.IsEntranceHall && room.HallDuelWasConcluded)));

    public bool MustDefeatHallExitGuard => HasHallExitGuard && !CurrentRoom.HallExitGuardDefeated;
    public bool MustDefeatHallExitGuardAt(MapNode exit) => MustDefeatHallExitGuard && CurrentRoom.IsHallMainExit(exit);

    public bool HasAcknowledgedHallDuelOutro(NodeId exitNodeId, CombatId duelId)
        => Mode == RunMode.Normal && GeneratorVersion == Room.InfiniteWayLayout
            && CurrentRoomIndex > 0
            && _rooms.Any(room => room.Id != CurrentRoomId && room.IsEntranceHall
                && room.HasAcknowledgedHallDuelOutro(exitNodeId, duelId));

    public void EnsureCanAcknowledgeHallDuelOutro(NodeId exitNodeId, CombatId duelId)
    {
        EnsureActive();
        if (!HasHallExitGuard || HasPendingRewardOffer || ActiveCombatId != duelId
            || _activeTacticalCombat is not { Status: CombatStatus.ScriptedDefeat } combat
            || combat.Id != duelId || combat.RoomId != CurrentRoomId || combat.NodeId != exitNodeId
            || CurrentRoom.CurrentSelectedNode is not { } exit || exit.Id != exitNodeId || !CurrentRoom.IsHallMainExit(exit)
            || combat.Enemies.Count != 1 || !Combats.Tactical.TacticalCombat.IsHallHimlit(combat.Enemies.Single()))
            throw new DomainException("Aucune conclusion de duel ne correspond à cette porte.");
    }

    public void SelectHallExitGuard(NodeId exitNodeId)
    {
        EnsureActive();
        if (!MustDefeatHallExitGuardAt(CurrentRoom.GetNode(exitNodeId)) || HasActiveCombat || HasPendingRewardOffer)
            throw new DomainException("La confrontation à la porte n’est pas disponible.");
        CurrentRoom.SelectNode(exitNodeId);
    }

    public void ResolveCurrentEvent()
    {
        EnsureActive();

        if (CurrentRoom.CurrentSelectedNode is { } exit && MustDefeatHallExitGuardAt(exit))
            throw new DomainException("Him’Lit doit être vaincu pour ouvrir la porte.");
        CurrentRoom.ResolveSelectedNodeEvent();
    }

    public const int RestRecoveryPercent = 25;

    public void ResolveCurrentRest()
    {
        if (CurrentRoom.CurrentSelectedNode?.EventType != NodeEventType.Rest || HasActiveCombat)
            throw new DomainException("Aucun repos n’est disponible ici.");

        // Resolve first: a retry cannot reapply care to a node already closed.
        ResolveCurrentEvent();
        RecoverFromRest();
    }

    public const int HallTreasurePalaceShards = 15;

    public IEnumerable<NodeId> VisibleHallTreasureNodeIds()
    {
        if (Status != RunStatus.Active || Mode != RunMode.Normal || CurrentRoom.State != RoomState.Active)
            yield break;

        foreach (var site in CurrentRoom.HallTreasureSites())
        {
            var state = CurrentRoom.HallTreasureStateOf(site.Id);
            if (state == HallTreasureState.Claimed) continue;
            // Do not advertise a missed side stop or a fight the party has fled.
            if (CurrentRoom.CurrentNodeId.HasValue && site.Row <= CurrentRoom.CurrentNodeDepth
                && (CurrentRoom.CurrentNodeId != site.Id
                    || site.State == NodeState.Resolved && state != HallTreasureState.Available))
                continue;
            yield return site.Id;
        }
    }

    public bool CanClaimHallTreasure(NodeId nodeId) => CurrentRoom.CurrentNodeId == nodeId
        && !HasActiveCombat && !HasPendingRewardOffer && VisibleHallTreasureNodeIds().Contains(nodeId)
        && CurrentRoom.HallTreasureStateOf(nodeId) == HallTreasureState.Available;

    public void ClaimHallTreasure(NodeId nodeId)
    {
        if (!CanClaimHallTreasure(nodeId))
            throw new DomainException("Le trésor est accessible après la résolution de l’étape, tant que tu es sur ce nœud.");
        CurrentRoom.RecordHallTreasureClaim(nodeId);
        AppendJournalEntry($"Trésor ramassé : +{HallTreasurePalaceShards} Éclats du Palais.");
    }

    public bool CanUseHallExitRest => Status == RunStatus.Active && Mode == RunMode.Normal
        && CurrentRoom.IsEntranceHall && CurrentRoom.State == RoomState.Active
        && !HasActiveCombat && !HasPendingRewardOffer && !CurrentRoom.HallExitRestUsed
        && CurrentRoom.AvailableNodes.Any(CurrentRoom.IsHallMainExit)
        // Older saved maps already offer their own rest on the last row.
        && !CurrentRoom.Nodes.Any(node => node.EventType == NodeEventType.Rest && node.Row == CurrentRoom.MaxNodeDepth - 1);

    public void UseHallExitRest()
    {
        if (!CanUseHallExitRest)
            throw new DomainException("Le feu de sortie n’est pas disponible.");
        CurrentRoom.RecordHallExitRest();
        RecoverFromRest();
    }

    private void RecoverFromRest()
    {
        if (CurrentRoom.IsEntranceHall && _memoryFragments.Any(f => f.StartsWith("palace.v2.", StringComparison.Ordinal))
            && !_memoryFragments.Contains("palace.rest"))
        {
            _memoryFragments.Add("palace.rest");
            var party = PlayerSnapshot?.Characters ?? [];
            if (party.Any(m => m.DisplayName == "Mané" && m.CurrentVitality > 0 && m.CurrentVitality < m.StatBlock.MaxVitality)
                && party.Any(m => m.DisplayName == "Mina" && m.CurrentVitality > 0))
                _memoryFragments.Add("palace.rest.mina");
            if (_memoryFragments.Contains("palace.choice.start.accept"))
                _memoryFragments.Add("palace.rest.sealed");
        }
        if (!PlayerState.IsDefeated)
        {
            var vitality = PercentOf(PlayerState.MaxVitality, RestRecoveryPercent);
            if (vitality > 0)
                PlayerState.Heal(vitality);
            var mana = PercentOf(PlayerState.MaxMana, RestRecoveryPercent);
            PlayerState.GainMana(Math.Min(mana, PlayerState.MaxMana - PlayerState.Mana));
            CurrentHp = PlayerState.CurrentVitality;
        }

        foreach (var member in (PlayerSnapshot?.Characters ?? []).Skip(1).Where(member => member.CurrentVitality > 0))
            ApplyItemEffectToCompanion(member, RunItemEffectType.HealAndManaRestorePercent, RestRecoveryPercent);
    }

    public void ProgressCurrentRoom()
    {
        EnsureActive();

        CurrentRoom.ReturnToExploration();
    }

    /// <summary>
    /// Walks the party through a confirmed room exit (see NodeEventType.Exit) — "valider la
    /// sortie". Requires a reachable exit, nothing else pending and, at the end of the
    /// first Hall, victory against its guard. Increments
    /// <see cref="CurrentRoomIndex"/> and stays <see cref="RunStatus.Active"/>. Signals which floor-end payouts
    /// are due when this transition just crossed a floor boundary (see
    /// <see cref="ConsumeFloorEndModifiers"/>).
    /// </summary>
    public FloorEndModifierConsumptionResult ConfirmRoomExit(
        NodeId exitNodeId, Room nextRoom, bool applyRoomTraversalDrain = false, CombatId? completedDuelId = null)
    {
        EnsureActive();
        if (completedDuelId is { } duelId) EnsureCanAcknowledgeHallDuelOutro(exitNodeId, duelId);

        if (HasActiveCombat && completedDuelId is null)
        {
            throw new DomainException("Cannot confirm this exit: run has an active combat.");
        }

        if (HasPendingRewardOffer)
        {
            throw new DomainException(
                "Cannot confirm this exit: run has a pending reward offer that must be selected first.");
        }

        if (nextRoom.Depth != CurrentDepth + 1)
        {
            throw new DomainException("Next room depth must be current depth + 1.");
        }

        var exitNode = CurrentRoom.GetNode(exitNodeId);
        if (MustDefeatHallExitGuardAt(exitNode) && completedDuelId is null)
            throw new DomainException("La confrontation de Him’Lit doit d’abord se conclure.");

        if (exitNode.EventType != NodeEventType.Exit
            || (completedDuelId is null && !CurrentRoom.AvailableNodes.Contains(exitNode)))
            throw new DomainException("Cette sortie n’est pas reliée à ton chemin.");

        var enteringFirstPalier = HasHallExitGuard && CurrentRoom.IsHallMainExit(exitNode) && nextRoom.IsPalier;
        _roomSnapshot = CreateSnapshot();

        // The guard fight already resolved and marked this exit. Reusing the same node is
        // deliberate: the next click takes the door without creating a second combat.
        if (completedDuelId is { } acknowledged)
        {
            CurrentRoom.ResolveSelectedNodeEvent();
            CurrentRoom.RecordHallDuelOutro(acknowledged);
            ActiveCombatId = null;
            _activeTacticalCombat = null;
            PlayerState.ClearGuard();
        }
        else if (exitNode.State != NodeState.Resolved)
        {
            CurrentRoom.SelectNode(exitNodeId);
            CurrentRoom.ResolveSelectedNodeEvent();
        }

        // The story departure neither awards a victory nor charges an empty-room drain.
        if (applyRoomTraversalDrain && completedDuelId is null)
            OnRoomEnteredWithoutCombat();

        return EnterConfirmedRoom(nextRoom, enteringFirstPalier);
    }

    private FloorEndModifierConsumptionResult EnterConfirmedRoom(Room nextRoom, bool restoreVitality)
    {
        var previousFloorIndex = FloorIndex;
        _runItems.RemoveAll(item =>
            item.GroundRoomId == CurrentRoom.Id.Value);

        // "Loi du Répit" (law.repit): laws suspended for the room now being left resume —
        // done before the floor-end sweep below so a resumed UntilFloorEnds modifier can
        // still be correctly consumed if this same transition also crosses a floor boundary.
        ResumeSuspendedSevereLawModifiers();
        ExpireRoomLawEffects(CurrentRoomId.Value);
        ConsumeRoomWeather(CurrentRoomId.Value);

        // Run sans fin : aucune profondeur maximale. Reaching authored content never changes
        // the Run lifecycle; only an explicit terminal outcome resolves it.
        _rooms.Add(nextRoom);
        CurrentRoomId = nextRoom.Id;
        CurrentRoomIndex++;
        Status = RunStatus.Active;

        // The duel still ends at 1 HP. The first Hall door restores vitality on arrival,
        // once, before the new room state is persisted; mana is not part of this recovery.
        if (restoreVitality)
            RestorePartyVitality();

        ApplyForcedWeatherPlanToCurrentRoom();

        return FloorIndex != previousFloorIndex
            ? ConsumeFloorEndModifiers()
            : FloorEndModifierConsumptionResult.None;
    }

    private void RestorePartyVitality()
    {
        PlayerState.RestoreFullVitality();
        CurrentHp = PlayerState.CurrentVitality;

        foreach (var member in PlayerSnapshot?.Characters ?? [])
            member.UpdateCurrentResources(member.StatBlock.MaxVitality, member.CurrentMana);
    }

    public void CompleteRun(DateTimeOffset endedAt)
    {
        ResolveRun(RunOutcome.Success, endedAt);
    }

    public void FailRun(DateTimeOffset endedAt)
    {
        ResolveRun(RunOutcome.Defeat, endedAt);
    }

    public void Abandon(DateTimeOffset endedAt)
    {
        if (GetSpatialMerchantIntent() is not null)
            throw new DomainException("Récupère d’abord le règlement en cours au Comptoir.");
        ResolveRun(RunOutcome.Abandon, endedAt);
    }

    private void ResolveRun(RunOutcome outcome, DateTimeOffset endedAt)
    {
        if (Status == RunStatus.Resolved)
            throw new DomainException("Run is already closed.");

        Status = RunStatus.Resolved;
        Outcome = outcome;
        EndedAt = endedAt;
    }

    /// <summary>
    /// Suspends the run at a safe point and returns the player to the main menu. The run can
    /// be resumed later.
    /// </summary>
    /// <remarks>
    /// Safe point: nothing in progress — no boss dependency anymore (the boss no longer gates
    /// anything, see Run.ConfirmRoomExit). The run must be <see cref="RunStatus.Active"/>, with
    /// no active combat, no pending reward offer, and the current room back in free exploration
    /// (not mid node-selection/resolution).
    /// </remarks>
    public void SaveAndExit(DateTimeOffset savedAt)
    {
        EnsureActive();

        if (CurrentRoom.State != RoomState.Active)
        {
            throw new DomainException(
                "Cannot save and exit: the current room's event must be resolved first.");
        }

        if (HasActiveCombat)
        {
            throw new DomainException("Cannot save and exit: run has an active combat.");
        }

        if (HasPendingRewardOffer)
        {
            throw new DomainException(
                "Cannot save and exit: run has a pending reward offer that must be selected first.");
        }

        _preSuspendStatus = Status;
        Status = RunStatus.Suspended;
        SavedAt = savedAt;
    }

    /// <summary>
    /// Resumes the run from a suspended state, restoring the pre-suspend status
    /// so the player can continue from where they left off.
    /// </summary>
    public void Resume()
    {
        if (Status != RunStatus.Suspended)
        {
            throw new DomainException("Cannot resume a run that is not suspended.");
        }

        if (_preSuspendStatus is null)
        {
            throw new DomainException(
                "Cannot resume: pre-suspend status is missing. The run may have been saved by an older version.");
        }

        var restoredStatus = _preSuspendStatus.Value;
        Status = restoredStatus;
        SavedAt = null;
        _preSuspendStatus = null;

        // Recreate a snapshot so the player can exit the room again after resuming.
        if (restoredStatus == RunStatus.Active)
        {
            _roomSnapshot = CreateSnapshot();
        }
    }

    /// <summary>
    /// Attache le combat tactique à la run en garantissant l'unicité du combat actif.
    /// </summary>
    public void StartTacticalCombat(Combats.Tactical.TacticalCombat combat)
    {
        if (ExplorationMode == ExplorationMode.Spatial)
            throw new DomainException("Une rencontre spatiale requiert un site d’engagement explicite.");

        AttachTacticalCombat(combat);
    }

    private void AttachTacticalCombat(Combats.Tactical.TacticalCombat combat)
    {
        ArgumentNullException.ThrowIfNull(combat);

        if (combat.Id.Value == Guid.Empty)
        {
            throw new DomainException("Combat id is required.");
        }

        if (combat.RunId != Id)
        {
            throw new DomainException("Combat does not belong to this run.");
        }

        if (combat.Status != CombatStatus.Active)
        {
            throw new DomainException("Combat must be active to be started.");
        }

        if (Status != RunStatus.Active)
        {
            throw new DomainException("Run must be active to start a combat.");
        }

        if (_activeTacticalCombat is not null)
        {
            throw new DomainException("Run already has an active combat.");
        }

        if (ActiveCombatId.HasValue && ActiveCombatId.Value != combat.Id)
        {
            throw new DomainException("Combat does not match the active run combat.");
        }

        if (CurrentRoom.CurrentSelectedNode is { } exit && MustDefeatHallExitGuardAt(exit)
            && (combat.RoomId != CurrentRoomId || combat.NodeId != exit.Id || combat.FleePermitted
                || combat.Enemies.Count != 1 || combat.Enemies.Single().SourceKey != HallExitGuardEnemyKey))
            throw new DomainException("Ce combat ne correspond pas au gardien de la porte.");

        ActiveCombatId = combat.Id;
        _activeTacticalCombat = combat;
        combat.BindHallSconces(CurrentRoom);
        // The combat and these receipts are stored together on this aggregate.
        if (combat.HallCrackedTrayWatchApplied && !MemoryFragments.Contains(HallCrackedTrayEffects.WatchConsumed))
            AddMemoryFragment(HallCrackedTrayEffects.WatchConsumed);
        if (combat.HallCrackedTrayReportApplied && !MemoryFragments.Contains(HallCrackedTrayEffects.ReportConsumed))
            AddMemoryFragment(HallCrackedTrayEffects.ReportConsumed);
    }

    /// <summary>
    /// Le combat tactique en cours, ou une erreur explicite s'il n'y en a pas. Les commandes
    /// tactiques passent toutes par là plutôt que de déréférencer
    /// <see cref="ActiveTacticalCombat"/>.
    /// </summary>
    public Combats.Tactical.TacticalCombat RequireActiveTacticalCombat()
    {
        if (_activeTacticalCombat is null)
        {
            throw new DomainException("Run has no active tactical combat.");
        }

        if (_activeTacticalCombat.Status == CombatStatus.ScriptedDefeat)
            throw new DomainException("Le duel de Him’Lit est terminé.");
        return _activeTacticalCombat;
    }

    public void CompleteActiveCombat(CombatId combatId)
    {
        if (ExplorationMode == ExplorationMode.Spatial)
            throw new DomainException("Un combat spatial doit être résolu par son issue tactique.");

        if (!HasActiveCombat)
        {
            throw new DomainException("Run has no active combat.");
        }

        if (ActiveCombatId != combatId)
        {
            throw new DomainException("Combat does not match the active run combat.");
        }

        if (CurrentRoom.CurrentSelectedNode is { } exit && MustDefeatHallExitGuardAt(exit))
            throw new DomainException("La victoire tactique contre Him’Lit est requise.");

        ActiveCombatId = null;
        _activeTacticalCombat = null;
        PlayerState.ClearGuard();

        ResolveCurrentEvent();
    }

    /// <summary>
    /// Clôt le combat tactique en cours sur une victoire.
    /// </summary>
    public void CompleteActiveCombat()
    {
        var status = _activeTacticalCombat?.Status;

        if (status is null)
        {
            throw new DomainException("Run has no active combat.");
        }

        if (status != CombatStatus.Completed)
        {
            throw new DomainException("Active combat must be completed before resolving combat victory.");
        }

        if (ExplorationMode == ExplorationMode.Spatial)
        {
            SettleSpatialHallEncounter("won");
            OnCombatWon();
            ClearActiveSpatialCombat();
            return;
        }

        var guardVictory = CurrentRoom.CurrentSelectedNode is { } exit
            && MustDefeatHallExitGuardAt(exit)
            && _activeTacticalCombat!.RoomId == CurrentRoomId && _activeTacticalCombat.NodeId == exit.Id
            && _activeTacticalCombat.Enemies.Count == 1
            && _activeTacticalCombat.Enemies.Single() is { SourceKey: HallExitGuardEnemyKey, IsDefeated: true };
        OnCombatWon();
        if (Mode == RunMode.Normal) CurrentRoom.UnlockTreasureAtCurrentNode();

        ActiveCombatId = null;
        _activeTacticalCombat = null;
        PlayerState.ClearGuard();

        if (guardVictory)
        {
            CurrentRoom.ResolveSelectedNodeEvent();
            CurrentRoom.RecordHallExitGuardVictory();
        }
        else
            ResolveCurrentEvent();
    }

    /// <inheritdoc cref="CompleteActiveCombat"/>
    public void FailActiveCombat(DateTimeOffset endedAt)
    {
        var status = _activeTacticalCombat?.Status;

        if (status is null)
        {
            throw new DomainException("Run has no active combat.");
        }

        if (status != CombatStatus.Failed)
        {
            throw new DomainException("Active combat must be failed before resolving combat defeat.");
        }

        if (ExplorationMode == ExplorationMode.Spatial)
        {
            SettleSpatialHallEncounter("defeated");
            ClearActiveSpatialCombat();
        }
        else
        {
            ActiveCombatId = null;
            _activeTacticalCombat = null;
            PlayerState.ClearGuard();
        }
        ResolveRun(RunOutcome.Defeat, endedAt);
    }

    /// <summary>
    /// Résout un combat normal par la sortie tactique. L'événement est consommé, sans victoire,
    /// sans récompense et sans déclencher les effets de fin de combat gagnée.
    /// </summary>
    public void EscapeActiveCombat()
    {
        if (CurrentRoom.CurrentSelectedNode is { } exit && MustDefeatHallExitGuardAt(exit))
            throw new DomainException("La porte reste fermée tant que Him’Lit n’est pas vaincu.");

        if (_activeTacticalCombat?.Status != CombatStatus.Escaped)
            throw new DomainException("Active tactical combat must be escaped before resolving a flee.");

        if (ExplorationMode == ExplorationMode.Spatial)
        {
            SettleSpatialHallEncounter("fled");
            ClearActiveSpatialCombat();
            PendingRewardOfferId = null;
            return;
        }

        ActiveCombatId = null;
        _activeTacticalCombat = null;
        PlayerState.ClearGuard();
        PendingRewardOfferId = null;
        ResolveCurrentEvent();
    }

    public void SetPendingRewardOffer(RewardOfferId rewardOfferId)
    {
        if (rewardOfferId.Value == Guid.Empty)
        {
            throw new DomainException("Reward offer id is required.");
        }

        if (Status != RunStatus.Active)
        {
            throw new DomainException("Run must be active to set a pending reward offer.");
        }

        if (HasPendingRewardOffer)
        {
            throw new DomainException("Run already has a pending reward offer.");
        }

        PendingRewardOfferId = rewardOfferId;
    }

    public void ClearPendingRewardOffer()
    {
        if (GetSpatialMerchantIntent() is not null)
            throw new DomainException("Le règlement du Comptoir doit libérer sa propre réservation.");
        if (!HasPendingRewardOffer)
        {
            throw new DomainException("Run has no pending reward offer.");
        }

        PendingRewardOfferId = null;
    }

    public void ApplyHeal(int amount)
    {
        if (amount <= 0)
        {
            throw new DomainException("Heal amount must be positive.");
        }

        CurrentHp = Math.Min(MaxHp, CurrentHp + amount);
    }

    /// <summary>
    /// Out-of-combat vitality loss (e.g. an NPC consequence). Clamped to a minimum of 1
    /// so a map encounter never kills the player directly.
    /// </summary>
    public void ApplyVitalityLoss(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CurrentHp = Math.Max(1, CurrentHp - amount);
        PlayerState?.LoseVitality(amount, floor: 1);
    }

    /// <summary>Percentage of <see cref="RunModifierType.RoomTraversalHpDrain"/>'s "Dévoration" drain.</summary>
    private const int RoomTraversalHpDrainPercent = 3;

    /// <summary>Percentage of max vitality "Dévoration" restores per combat WON.</summary>
    private const int DevorationCombatWinRestorePercent = 5;

    /// <summary>
    /// "Dévoration" — when the <see cref="RunModifierType.RoomTraversalHpDrain"/> law is
    /// active and the player traverses a room without resolving any combat node in it,
    /// drains <see cref="RoomTraversalHpDrainPercent"/>% of max vitality. Called by the
    /// room-transition handler once it determines the room just left had no Combat/Elite/
    /// RoomBoss resolution.
    /// </summary>
    public void OnRoomEnteredWithoutCombat()
    {
        if (!_runModifiers.Any(m => m.Type == RunModifierType.RoomTraversalHpDrain && !m.IsConsumed))
            return;

        ApplyVitalityLoss(PercentOf(MaxHp, RoomTraversalHpDrainPercent));
    }

    /// <summary>
    /// "Dévoration" — the other half of law.devoration: "chaque combat remporté
    /// restaure 5%" of max vitality, under the same <see cref="RunModifierType.RoomTraversalHpDrain"/>
    /// modifier as the room-traversal drain. Called from <see cref="CompleteActiveCombat()"/>
    /// on every combat victory.
    /// </summary>
    private void OnCombatWon()
    {
        if (!_runModifiers.Any(m => m.Type == RunModifierType.RoomTraversalHpDrain && !m.IsConsumed))
            return;

        var restoreAmount = PercentOf(MaxHp, DevorationCombatWinRestorePercent);
        if (restoreAmount > 0)
            ApplyHeal(restoreAmount);
    }

    public void ApplyStatBonus(string stat, int value)
    {
        if (string.IsNullOrWhiteSpace(stat))
        {
            throw new DomainException("Stat name is required.");
        }

        switch (stat.Trim().ToLowerInvariant())
        {
            case "attack":
                Attack += value;
                break;

            case "defense":
                Defense += value;
                break;

            case "speed":
                Speed += value;
                break;

            case "all":
                Attack += value;
                Defense += value;
                break;

            default:
                throw new DomainException($"Unknown stat: '{stat}'.");
        }
    }

    public void AddMemoryFragment(string fragmentKey)
    {
        if (string.IsNullOrWhiteSpace(fragmentKey))
        {
            throw new DomainException("Memory fragment key is required.");
        }

        var key = fragmentKey.Trim();
        if (key.StartsWith(SpatialHallEncounterPrefix, StringComparison.Ordinal)
            || key.StartsWith(SpatialPalaceDiscoveryPrefix, StringComparison.Ordinal)
            || key.StartsWith(SpatialPalaceChoicePrefix, StringComparison.Ordinal))
            throw new DomainException("Cette clé est réservée au suivi des rencontres spatiales.");

        _memoryFragments.Add(key);
    }

    /// <summary>
    /// Appends a line to the run's journal (Carnet de bord), auto-tagged with the room the run
    /// is currently in. A silent no-op when <see cref="JournalEnabled"/> is false, so callers
    /// don't need to guard every call site.
    /// </summary>
    public void AppendJournalEntry(string text)
    {
        if (!JournalEnabled || string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        _journalEntries.Add(new RunJournalEntry(CurrentRoomIndex, CurrentRoom.CatalogBinding?.DisplayName, text.Trim()));
    }

    public void ApplyReward(RewardChoice choice)
        => ApplyReward(choice, catalogItem: null, respectBagCapacity: false);

    /// <summary>Apply a selected reward. Returns the ID of an item placed on the ground when the bag cannot hold it.</summary>
    public RunItemId? ApplyReward(RewardChoice choice, RunItem? catalogItem, bool respectBagCapacity)
    {
        ArgumentNullException.ThrowIfNull(choice);

        if (Status is RunStatus.Resolved or RunStatus.Suspended)
        {
            throw new DomainException("Closed runs cannot receive rewards.");
        }

        if (!HasPendingRewardOffer)
        {
            throw new DomainException("Run has no pending reward offer.");
        }

        switch (choice.RewardType)
        {
            case RewardType.Heal:
                var healAmount = ParsePayloadAmount(choice, "heal");
                ApplyHeal(healAmount);
                PlayerState.Heal(healAmount);
                break;

            case RewardType.TemporaryItem:
                var item = catalogItem ?? CreateRunItemFromPayload(choice.PayloadKey);
                if (GetRewardItemOrigin(choice, respectBagCapacity) is { } origin)
                    item.RecordOrigin(origin);
                if (respectBagCapacity)
                {
                    item.PlaceOnGround(CurrentRoom.Id.Value);
                    _runItems.Add(item);
                    return TryCollectGroundItem(item) ? null : item.Id;
                }

                AddRunItem(item);
                break;

            case RewardType.MemoryFragment:
                AddMemoryFragment(choice.PayloadKey);
                break;

            case RewardType.Decline:
                // No-op: the player walked away from the offer (e.g. a merchant's
                // "Refuser") without spending anything or receiving anything.
                break;

            default:
                throw new DomainException($"Reward type '{choice.RewardType}' is not supported.");
        }

        return null;
    }

    public RunItemOrigin? GetRewardItemOrigin(RewardChoice choice, bool combatReward)
    {
        var roomName = CurrentRoom.CatalogBinding?.DisplayName;
        if (combatReward)
            return new RunItemOrigin(RunItemOriginKind.Combat, roomName, choice.SourceEnemyDisplayName);

        if (CurrentRoom.CurrentNodeId is not { } nodeId)
            return null;

        return CurrentRoom.GetNode(nodeId).EventType switch
        {
            NodeEventType.Merchant => new RunItemOrigin(RunItemOriginKind.Merchant, roomName),
            NodeEventType.Item => new RunItemOrigin(RunItemOriginKind.Exploration, roomName),
            _ => null
        };
    }

    public void ApplyRewardEffect(RewardChoice choice)
    {
        ApplyReward(choice);
    }

    // Direct grants (such as authored NPC offerings) bypass bag capacity. Combat loot uses
    // the capacity-aware ground collection path so an uncollected reward stays in the room.
    public void AddRunItem(RunItem item, RunItemOrigin? origin = null)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (origin is not null)
            item.RecordOrigin(origin);
        item.CollectFromGround();
        var existing = FindInventoryStackFor(item);

        if (existing is not null)
        {
            existing.MergeStack(item);
        }
        else
        {
            _runItems.Add(item);
        }

        ApplyItemGrantModifiers(item.EffectType, item.EffectAmount, item.DefinitionKey);
    }

    /// <summary>Spends a run material and refines the same owned equipment instance.</summary>
    public void UpgradeOwnedEquipment(RunItem upgraded, string materialKey)
    {
        ArgumentNullException.ThrowIfNull(upgraded);
        if (Status != RunStatus.Active || HasActiveCombat)
            throw new DomainException("Equipment can only be upgraded between combats.");

        var index = _runItems.FindIndex(item => item.Id == upgraded.Id && !item.IsOnGround);
        if (index < 0)
            throw new DomainException("The equipment is not owned by this run.");
        var previous = _runItems[index];
        if (previous.Type is not (RunItemType.Equipment or RunItemType.Weapon)
            || previous.Type != upgraded.Type || (int)upgraded.Rarity != (int)previous.Rarity + 1
            || previous.Quantity != 1 || upgraded.Quantity != 1 || previous.Origin != upgraded.Origin
            || upgraded.IsOnGround)
            throw new DomainException("The upgrade must preserve ownership and advance exactly one rarity.");

        var expectedMaterial = upgraded.Rarity == RunItemRarity.Chromatic
            ? RunItem.PalaceChromaticShardKey : RunItem.PalaceForgeShardKey;
        if (!string.Equals(materialKey, expectedMaterial, StringComparison.Ordinal))
            throw new DomainException("The selected material does not match the upgrade tier.");

        var material = RunItems.FirstOrDefault(item => item.DefinitionKey == materialKey
            && item.Type == RunItemType.Consumable && item.Quantity > 0)
            ?? throw new DomainException("No upgrade material is available.");
        _runItems[index] = upgraded;
        material.ConsumeOne();
        if (material.Quantity == 0) _runItems.Remove(material);
    }

    /// <summary>
    /// Capacity-aware add for exploration pickups. Merging into an existing stack never
    /// counts against capacity (it isn't a new distinct entry); a genuinely new item is
    /// rejected once <see cref="RunItemCapacity"/> distinct entries are already held.
    /// </summary>
    public bool TryAddRunItem(RunItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        item.CollectFromGround();
        var existing = FindInventoryStackFor(item);

        if (existing is not null)
        {
            if (!existing.CanAddQuantity(item.Quantity))
            {
                return false;
            }

            existing.MergeStack(item);
            return true;
        }

        if (RunItems.Count >= RunItemCapacity)
        {
            return false;
        }

        _runItems.Add(item);
        return true;
    }

    private RunItem? FindInventoryStackFor(RunItem incoming) =>
        _runItems.FirstOrDefault(item =>
            !item.IsOnGround && item.DefinitionKey == incoming.DefinitionKey
            && item.Type == incoming.Type && item.EffectiveMaxStack > 1
            // Chromatic shards may overflow into independently carried stacks.
            // Legacy items retain their single-stack capacity semantics.
            && (incoming.DefinitionKey != RunItem.PalaceChromaticShardKey || item.CanAddQuantity(incoming.Quantity)));

    private bool TryCollectGroundItem(RunItem groundItem)
    {
        var stack = FindInventoryStackFor(groundItem);

        if (stack is not null)
        {
            if (!stack.CanAddQuantity(groundItem.Quantity))
                return false;

            stack.MergeStack(groundItem);
            _runItems.Remove(groundItem);
            ApplyItemGrantModifiers(
                groundItem.EffectType,
                groundItem.EffectAmount,
                groundItem.DefinitionKey);
            return true;
        }

        if (RunItems.Count >= RunItemCapacity)
            return false;

        groundItem.CollectFromGround();
        ApplyItemGrantModifiers(
            groundItem.EffectType,
            groundItem.EffectAmount,
            groundItem.DefinitionKey);
        return true;
    }

    /// <summary>Add encounter loot to the room and collect it while inventory capacity allows.</summary>
    public void DropCombatLootOnGround(IReadOnlyCollection<RunItem> items, RunItemOrigin? origin = null)
    {
        EnsureActive();

        foreach (var item in items)
        {
            item.RecordOrigin(origin ?? new RunItemOrigin(RunItemOriginKind.GroundLoot, CurrentRoom.CatalogBinding?.DisplayName));
            item.PlaceOnGround(CurrentRoom.Id.Value);
            _runItems.Add(item);
            TryCollectGroundItem(item);
        }
    }

    /// <summary>
    /// Resolves the explicit inventory choice made after a ground pickup was blocked.
    /// The selected held item is left in the current room and the ground item takes
    /// its inventory slot, so the operation never deletes loot or exceeds capacity.
    /// </summary>
    public void SwapGroundItemIntoInventory(RunItemId groundItemId, RunItemId heldItemId)
    {
        EnsureActive();

        if (groundItemId == heldItemId)
            throw new DomainException("Ground and held items must be different.");

        var groundItem = _runItems.FirstOrDefault(item => item.Id == groundItemId)
            ?? throw new DomainException("Ground item was not found.");
        var heldItem = _runItems.FirstOrDefault(item => item.Id == heldItemId)
            ?? throw new DomainException("Held item was not found.");

        if (!groundItem.IsOnGround || groundItem.GroundRoomId != CurrentRoom.Id.Value)
            throw new DomainException("The selected ground item is not in the current room.");
        if (heldItem.IsOnGround || IsRunItemEquipped(heldItemId))
            throw new DomainException("The selected replacement is not held in the inventory.");

        ConsumeItemGrantModifiers(heldItem.DefinitionKey);
        heldItem.PlaceOnGround(CurrentRoom.Id.Value);
        groundItem.CollectFromGround();
        ApplyItemGrantModifiers(
            groundItem.EffectType,
            groundItem.EffectAmount,
            groundItem.DefinitionKey);
    }

    private void ConsumeItemGrantModifiers(string definitionKey)
    {
        var now = DateTime.UtcNow;
        foreach (var modifier in _runModifiers.Where(modifier =>
                     !modifier.IsConsumed
                     && string.Equals(modifier.SourceType, "RunItem", StringComparison.Ordinal)
                     && string.Equals(modifier.SourceKey, definitionKey, StringComparison.Ordinal)))
        {
            modifier.Consume(now);
        }
    }

    public void EnrichLastAddedItem(
        string definitionVersion,
        string? narrativeText,
        string category,
        string usageMode,
        string lifecycle,
        int maxStack,
        bool isUsableInCombat,
        bool isUsableOutsideCombat,
        Guid sourceRewardOptionId,
        bool isContainer = false,
        int? containerCapacity = null,
        bool isLiquid = false)
        => EnrichLastAddedItem(
            definitionVersion,
            narrativeText,
            category,
            usageMode,
            lifecycle,
            maxStack,
            isUsableInCombat,
            isUsableOutsideCombat,
            sourceRewardOptionId,
            isContainer,
            containerCapacity,
            isLiquid,
            tacticalRange: 1,
            tacticalAreaShape: "Single",
            requiresLineOfSight: false);

    public void EnrichLastAddedItem(
        string definitionVersion,
        string? narrativeText,
        string category,
        string usageMode,
        string lifecycle,
        int maxStack,
        bool isUsableInCombat,
        bool isUsableOutsideCombat,
        Guid sourceRewardOptionId,
        bool isContainer,
        int? containerCapacity,
        bool isLiquid,
        int tacticalRange,
        string tacticalAreaShape,
        bool requiresLineOfSight)
    {
        var lastItem = _runItems.LastOrDefault();
        if (lastItem is null) return;

        var enriched = RunItem.Rehydrate(
            lastItem.Id,
            lastItem.DefinitionKey,
            lastItem.DisplayName,
            lastItem.Description,
            lastItem.Type,
            lastItem.Rarity,
            lastItem.Quantity,
            lastItem.EffectType,
            lastItem.EffectAmount,
            lastItem.CreatedAtUtc,
            definitionVersion: definitionVersion,
            narrativeText: narrativeText,
            category: category,
            usageMode: usageMode,
            lifecycle: lifecycle,
            maxStack: maxStack,
            effectSummary: lastItem.EffectSummary,
            isUsableInCombat: isUsableInCombat,
            isUsableOutsideCombat: isUsableOutsideCombat,
            sourceRewardOptionId: sourceRewardOptionId,
            isContainer: isContainer,
            containerCapacity: containerCapacity,
            isLiquid: isLiquid,
            containedLiquidDefinitionKey: lastItem.ContainedLiquidDefinitionKey,
            tacticalRange: tacticalRange,
            tacticalAreaShape: tacticalAreaShape,
            requiresLineOfSight: requiresLineOfSight,
            groundRoomId: lastItem.GroundRoomId, origin: lastItem.Origin);

        var index = _runItems.FindIndex(i => i.Id == lastItem.Id);
        if (index >= 0)
        {
            _runItems[index] = enriched;
        }
    }

    /// <summary>
    /// Pours a liquid item's contents into an empty container item, consuming one unit of the
    /// liquid from the run inventory. Both items must already be in the run's inventory.
    /// </summary>
    /// <returns>Whether the poured liquid item was fully consumed (quantity reached zero).</returns>
    public bool PourLiquid(RunItemId containerId, RunItemId liquidItemId)
    {
        if (Status == RunStatus.Resolved)
            throw new DomainException("Cannot use items on a closed run.");

        var container = _runItems.FirstOrDefault(i => i.Id == containerId)
            ?? throw new DomainException($"Item '{containerId.Value}' not found in run inventory.");

        var liquidItem = _runItems.FirstOrDefault(i => i.Id == liquidItemId)
            ?? throw new DomainException($"Item '{liquidItemId.Value}' not found in run inventory.");

        if (!liquidItem.IsLiquid)
            throw new DomainException($"Item '{liquidItem.DefinitionKey}' is not a liquid.");

        container.PourLiquidInto(liquidItem.DefinitionKey);
        liquidItem.ConsumeOne();

        return liquidItem.Quantity == 0;
    }

    /// <summary>
    /// Empties a container item's contents, freeing it to receive a different liquid.
    /// </summary>
    public void EmptyContainer(RunItemId containerId)
    {
        var container = _runItems.FirstOrDefault(i => i.Id == containerId)
            ?? throw new DomainException($"Item '{containerId.Value}' not found in run inventory.");

        container.EmptyContents();
    }

    /// <summary>
    /// Adds a new modifier to the run. Duplicate (unconsumed) modifiers of the same type
    /// are allowed — they stack.
    /// </summary>
    public void AddRunModifier(RunModifier modifier)
    {
        ArgumentNullException.ThrowIfNull(modifier);

        if (Status == RunStatus.Resolved)
            throw new DomainException("Cannot add a modifier to a closed run.");

        _runModifiers.Add(modifier);
    }

    private const string ThresholdLanternSource = "threshold-lantern";

    private static bool IsThresholdLanternCharge(RunModifier modifier) =>
        modifier.Type == RunModifierType.ThresholdLanternCharge && modifier.SourceType == ThresholdLanternSource;

    public void AssignAmbientWeatherForCurrentRoom()
    {
        if (Mode != RunMode.Normal || _runModifiers.Any(modifier =>
            RoomWeather.IsInRoom(modifier, CurrentRoomId.Value) && modifier.SourceType == RoomWeather.AmbientSource))
            return;

        var climate = RoomWeather.Draw(Seed, Id.Value, CurrentRoomId.Value);
        AddRunModifier(RunModifier.Create(RunModifierType.RoomClimate, (int)climate,
            RunModifierDuration.UntilRoomEnds, RoomWeather.AmbientSource, "weather.campaign",
            stackPolicy: "Replace", expiresAtRoomId: CurrentRoomId.Value));
    }

    public void DebugSetCurrentRoomWeather(RoomClimate? climate)
    {
        EnsureWeatherCanChange();
        SetCurrentRoomWeather(climate.HasValue ? (int)climate.Value : 0,
            RoomWeather.DevToolsSource, $"devtools.room-climate.{CurrentRoomId.Value}");
    }

    private void EnsureWeatherCanChange()
    {
        EnsureActive();
        if (HasActiveCombat)
            throw new DomainException("Weather cannot be changed during combat.");
    }

    public void ForceWeather(int climateValue, int roomCount, string sourceKey)
    {
        EnsureWeatherCanChange();
        if (climateValue is < 5 or > 9)
            throw new DomainException("Unsupported canonical weather.");
        if (roomCount is < 1 or > 99)
            throw new DomainException("Forced weather duration must be between 1 and 99 rooms.");

        ConsumeActiveModifiers(RunModifierType.ForcedWeatherPlan);
        AddRunModifier(RunModifier.Create(
            RunModifierType.ForcedWeatherPlan,
            climateValue * 100 + roomCount,
            RunModifierDuration.UntilRunEnds,
            "Item",
            sourceKey,
            stackPolicy: "Replace"));
        ApplyForcedWeatherPlanToCurrentRoom();
    }

    public void RerollCurrentWeather(string sourceKey)
    {
        EnsureWeatherCanChange();
        var current = RoomWeather.ModifierFor(CurrentRoomId.Value, _runModifiers);
        var next = current?.Value switch
        {
            5 => 6,
            6 => 7,
            7 => 8,
            8 => 9,
            _ => 5
        };

        SetCurrentRoomWeather(next, RoomWeather.ItemSource, sourceKey);
    }

    private void ApplyForcedWeatherPlanToCurrentRoom()
    {
        var plan = _runModifiers
            .Where(m => m.Type == RunModifierType.ForcedWeatherPlan && !m.IsConsumed)
            .OrderByDescending(m => m.CreatedAtUtc)
            .FirstOrDefault();
        if (plan is null)
            return;

        var encoded = (int)Math.Round(plan.Value);
        var climate = encoded / 100;
        var remaining = encoded % 100;
        SetCurrentRoomWeather(climate, RoomWeather.ItemSource, plan.SourceKey);
        plan.Consume(DateTime.UtcNow);

        if (remaining > 1)
        {
            AddRunModifier(RunModifier.Create(
                RunModifierType.ForcedWeatherPlan,
                climate * 100 + remaining - 1,
                RunModifierDuration.UntilRunEnds,
                plan.SourceType,
                plan.SourceKey,
                stackPolicy: "Replace"));
        }
    }

    private void SetCurrentRoomWeather(int climateValue, string sourceType, string sourceKey)
    {
        ConsumeRoomWeather(CurrentRoomId.Value, sourceType);
        AddRunModifier(RunModifier.Create(
            RunModifierType.RoomClimate,
            climateValue,
            RunModifierDuration.UntilRoomEnds,
            sourceType,
            sourceKey,
            stackPolicy: "Replace",
            expiresAtRoomId: CurrentRoomId.Value));
    }

    private void ConsumeRoomWeather(Guid roomId, string? sourceType = null)
    {
        var now = DateTime.UtcNow;
        foreach (var modifier in _runModifiers.Where(modifier =>
            RoomWeather.IsInRoom(modifier, roomId) && !modifier.IsConsumed
            && (sourceType is null || modifier.SourceType == sourceType)))
        {
            modifier.Consume(now);
        }
    }

    private void ConsumeActiveModifiers(RunModifierType type)
    {
        var now = DateTime.UtcNow;
        foreach (var modifier in _runModifiers.Where(m => m.Type == type && !m.IsConsumed))
            modifier.Consume(now);
    }

    /// <summary>
    /// Returns all unconsumed modifiers of the specified type.
    /// </summary>
    public IReadOnlyCollection<RunModifier> GetActiveModifiers(RunModifierType type)
        => _runModifiers
            .Where(m => m.Type == type && !m.IsConsumed)
            .ToArray();

    /// <summary>
    /// Consumes all unconsumed modifiers whose duration is <see cref="RunModifierDuration.NextCombatOnly"/>.
    /// Call this after a combat resolves.
    /// </summary>
    public void ConsumeNextCombatModifiers()
    {
        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers
            .Where(m => m.Duration == RunModifierDuration.NextCombatOnly && !m.IsConsumed))
        {
            modifier.Consume(now);
        }
    }

    /// <summary>
    /// Consumes all unconsumed modifiers whose duration is <see cref="RunModifierDuration.UntilFloorEnds"/>.
    /// Called automatically from <see cref="MoveToNextRoom"/> whenever <see cref="FloorIndex"/> changes.
    /// </summary>
    public FloorEndModifierConsumptionResult ConsumeFloorEndModifiers()
    {
        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers
            .Where(m => m.Duration == RunModifierDuration.UntilFloorEnds && !m.IsConsumed))
        {
            if (modifier.Type == RunModifierType.SkillForgotten)
            {
                ForgottenSkillKey = null;
            }

            modifier.Consume(now);
        }

        return FloorEndModifierConsumptionResult.None;
    }

    private static RunItem CreateRunItemFromPayload(string payloadKey)
    {
        // Payload format: "item:<definitionKey>:<displayName>:<description>:<type>:<rarity>:<effectType>:<effectAmount>"
        var parts = payloadKey.Split(':', StringSplitOptions.TrimEntries);

        if (parts.Length < 8 || !string.Equals(parts[0], "item", StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("Invalid item reward payload format.");
        }

        var definitionKey = parts[1];
        var displayName = parts[2];
        var description = parts[3];
        var itemType = Enum.Parse<RunItemType>(parts[4], ignoreCase: true);
        var rarity = Enum.Parse<RunItemRarity>(parts[5], ignoreCase: true);
        var effectType = Enum.Parse<RunItemEffectType>(parts[6], ignoreCase: true);
        var effectAmount = int.Parse(parts[7]);

        return RunItem.Create(
            definitionKey,
            displayName,
            description,
            itemType,
            rarity,
            1,
            effectType,
            effectAmount);
    }

    /// <summary>
    /// Translates certain RunItemEffectTypes into a permanent (until-run-ends)
    /// RunModifier at the moment the item is granted — whether selected as a reward
    /// (<see cref="ApplyReward(RewardChoice)"/>) or given by an NPC (<see cref="AddRunItem"/>).
    /// </summary>
    private void ApplyItemGrantModifiers(RunItemEffectType effectType, int effectAmount, string definitionKey)
    {
        // Guard items create a permanent run-scoped StartingGuardBonus modifier.
        // The bonus stacks across multiple guard items but is capped at MaxStartingGuardBonus.
        if (effectType == RunItemEffectType.Guard && effectAmount > 0)
        {
            const int maxStartingGuardBonus = 30;
            var currentGuardBonus = _runModifiers
                .Where(m => m.Type == RunModifierType.StartingGuardBonus && !m.IsConsumed)
                .Sum(m => (int)m.Value);

            var cappedAmount = Math.Min(effectAmount, maxStartingGuardBonus - currentGuardBonus);
            if (cappedAmount > 0)
            {
                AddRunModifier(RunModifier.Create(
                    RunModifierType.StartingGuardBonus,
                    cappedAmount,
                    RunModifierDuration.UntilRunEnds,
                    "RunItem",
                    definitionKey));
            }
        }

        // Attack-type items override the hero's emotional attack type for the rest
        // of the run (effectAmount = int value of EmotionalType). Latest wins:
        // CombatFactory reads the most recent unconsumed override at combat creation.
        if (effectType == RunItemEffectType.AttackTypeOverride && effectAmount > 0)
        {
            AddRunModifier(RunModifier.Create(
                RunModifierType.AttackTypeOverride,
                effectAmount,
                RunModifierDuration.UntilRunEnds,
                "RunItem",
                definitionKey));
        }

        // Team-wide Speed bonus for as long as the item is held this run (e.g. Rêve
        // d'Erina: +5% team Speed). effectAmount is a whole percentage; stacks
        // additively with any other SpeedBonus modifier.
        if (effectType == RunItemEffectType.TeamSpeedBonus && effectAmount > 0)
        {
            AddRunModifier(RunModifier.Create(
                RunModifierType.SpeedBonus,
                effectAmount / 100.0,
                RunModifierDuration.UntilRunEnds,
                "RunItem",
                definitionKey));
        }
    }

    /// <summary>
    /// Applies a curse to the run, replacing any existing curse.
    /// </summary>
    public void ApplyCurse(ActiveCurse curse)
    {
        ArgumentNullException.ThrowIfNull(curse);

        if (Status == RunStatus.Resolved)
            throw new DomainException("Cannot apply a curse to a closed run.");

        _activeCurse = curse;
    }

    /// <summary>
    /// Clears the active curse after it has been consumed.
    /// </summary>
    public void ClearActiveCurse()
    {
        _activeCurse = null;
    }

    private static int ParsePayloadAmount(RewardChoice choice, string expectedPrefix)
    {
        var parts = choice.PayloadKey.Split(':', StringSplitOptions.TrimEntries);

        if (parts.Length != 2 ||
            !string.Equals(parts[0], expectedPrefix, StringComparison.OrdinalIgnoreCase) ||
            !int.TryParse(parts[1], out var amount))
        {
            throw new DomainException($"Invalid payload for reward type '{choice.RewardType}'.");
        }

        return amount;
    }

    /// <summary>Records the entry state after the campaign has promulgated the room’s law.</summary>
    public void CaptureRoomEntryState()
    {
        EnsureActive();
        _roomSnapshot = CreateSnapshot();
    }

    private void ExpireRoomLawEffects(Guid roomId)
    {
        var now = DateTime.UtcNow;
        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "PalaceLaw" && modifier.ExpiresAtRoomId == roomId && !modifier.IsConsumed))
        {
            modifier.Consume(now);
        }

        _activePalaceLaws.RemoveAll(law => law.ExpiresAtRoomId == roomId);
    }

    private RunSnapshot CreateSnapshot() => new(
        CurrentHp,
        Attack,
        Defense,
        Speed,
        [.. _memoryFragments],
        [.. _activePalaceLaws],
        [.. _runItems.Select(i => i.Id.Value)],
        [.. _runModifiers.Select(m => m.Id.Value)]);

    private void EnsureActive()
    {
        if (Status == RunStatus.Resolved)
        {
            throw new DomainException("Run is closed.");
        }

        if (Status == RunStatus.Suspended)
        {
            throw new DomainException("Run is suspended and cannot accept game actions until resumed.");
        }

        if (Status != RunStatus.Active)
        {
            throw new DomainException("Run must be active.");
        }
    }

    /// <summary>
    /// Exits the current room, rolling back all resources (HP, stats, memory
    /// fragments, active palace laws) to the state they were in when the room
    /// was first entered. The room is reset and the run is suspended so the
    /// player can resume later from the beginning of this room.
    /// </summary>
    public void ExitMidRoom(DateTimeOffset savedAt)
    {
        // This legacy operation restores pre-room fragments and inventory; spatial encounters
        // persist across sessions instead and may already have published their victory reward.
        if (ExplorationMode == ExplorationMode.Spatial)
            throw new DomainException("La traversée spatiale ne se réinitialise pas en quittant la pièce.");

        if (Status is RunStatus.Resolved or RunStatus.Suspended)
        {
            throw new DomainException("Run is closed.");
        }

        if (Status != RunStatus.Active)
        {
            throw new DomainException("Cannot exit mid-room: run must be active.");
        }

        if (HasActiveCombat)
        {
            throw new DomainException("Cannot exit mid-room: run has an active combat.");
        }

        if (HasPendingRewardOffer)
        {
            throw new DomainException("Cannot exit mid-room: run has a pending reward offer that must be selected first.");
        }

        if (_roomSnapshot is null)
        {
            throw new DomainException("Cannot exit mid-room: no room entry snapshot available.");
        }

        var snapshot = _roomSnapshot;
        _roomSnapshot = null;

        CurrentHp = snapshot.CurrentHp;
        Attack = snapshot.Attack;
        Defense = snapshot.Defense;
        Speed = snapshot.Speed;

        _memoryFragments.Clear();
        _memoryFragments.AddRange(snapshot.MemoryFragments);

        _activePalaceLaws.Clear();
        _activePalaceLaws.AddRange(snapshot.ActivePalaceLaws);

        // "Loi du Répit" (law.repit) can only have suspended laws within the room being
        // rolled back (its own duration is exactly one room) — undo that suspension too,
        // since the snapshot predates it and the severe modifiers below must come back
        // exactly as they were at room entry, not merely present-but-still-consumed.
        ResumeSuspendedSevereLawModifiers();

        var snapshotItemIds = snapshot.RunItemIds.ToHashSet();
        var hasHallWardrobe = Mode == RunMode.Normal
            && PlayerSnapshot?.Characters.Count == MaxPartySize
            && PlayerSnapshot.Characters.All(character => character.EquipmentBaseline is not null);
        _runItems.RemoveAll(item => !snapshotItemIds.Contains(item.Id.Value)
            && !(hasHallWardrobe && !item.IsOnGround
                && (item.IsPalaceWardrobeEquipment
                || item.DefinitionKey is RunItem.PalaceForgeShardKey or RunItem.PalaceChromaticShardKey)));

        var snapshotModifierIds = snapshot.RunModifierIds.ToHashSet();
        // The Lantern belongs to the whole traversal, not the room economy.
        // Rewinding the path must neither destroy an unused charge nor refund a spent one.
        _runModifiers.RemoveAll(mod => !snapshotModifierIds.Contains(mod.Id.Value)
            && !IsThresholdLanternCharge(mod)
            && !(mod.Type == RunModifierType.ThresholdLanternReveal && mod.SourceType == ThresholdLanternSource));

        var entryWeatherOverrides = _runModifiers
            .Where(modifier => RoomWeather.IsInRoom(modifier, CurrentRoomId.Value)
                && modifier.SourceType is RoomWeather.ItemSource or RoomWeather.DevToolsSource)
            .GroupBy(modifier => modifier.SourceType)
            .Select(group => group.OrderByDescending(modifier => modifier.CreatedAtUtc)
                .ThenByDescending(modifier => modifier.Id.Value).First());
        foreach (var modifier in entryWeatherOverrides)
            modifier.Unconsume();

        CurrentRoom.ResetProgress();

        _preSuspendStatus = RunStatus.Active;
        Status = RunStatus.Suspended;
        SavedAt = savedAt;
    }

    public void ActivatePalaceLaw(PalaceLaw law)
    {
        ArgumentNullException.ThrowIfNull(law);

        if (Status == RunStatus.Resolved)
            throw new DomainException("Cannot activate a palace law on a closed run.");

        if (RetiredPalaceLaws.Contains(law.Key))
            return;

        // Idempotent — same law key cannot be active twice.
        if (_activePalaceLaws.Any(activeLaw => activeLaw.Key == law.Key))
            return;

        if (law.Effects.Any(effect => effect.ModifierType == RunModifierType.RoomClimate))
        {
            EnsureWeatherCanChange();
            ReplaceActiveRoomClimateLaws();
        }

        if (law.Effects.Any(effect => effect.ModifierType == RunModifierType.SkillForgotten))
        {
            PickForgottenSkill();
        }

        _activePalaceLaws.Add(ActivePalaceLaw.From(law, CurrentRoomId.Value));

        // Apply each mechanical effect of the law as a RunModifier.
        foreach (var effect in law.Effects)
        {
            var expiresAtRoomId = effect.Duration == RunModifierDuration.UntilRoomEnds
                ? CurrentRoomId.Value
                : (Guid?)null;

            AddRunModifier(RunModifier.Create(
                effect.ModifierType,
                effect.Value,
                effect.Duration,
                sourceType: "PalaceLaw",
                sourceKey: law.Key,
                expiresAtRoomId: expiresAtRoomId));
        }

        if (law.Effects.Any(effect => effect.ModifierType == RunModifierType.SuspendSevereLaws))
        {
            SuspendActiveSevereLawModifiers();
        }
    }

    /// <summary>
    /// "Loi du Répit" (law.repit) — ACCALMIE: pauses every currently-active Sévère-polarity
    /// law's effects for the room by marking their unconsumed modifiers as consumed. Every
    /// consumption site across the engine already filters on RunModifier.IsConsumed, so
    /// pausing them this way needs no further wiring anywhere else. Reversed by
    /// <see cref="ResumeSuspendedSevereLawModifiers"/> once the room is left. Only laws active
    /// at the moment of promulgation are captured — matches the SFD (ambient promulgation
    /// only fires once per room entry, so no new Sévère law can appear mid-room under normal
    /// play).
    /// </summary>
    private void SuspendActiveSevereLawModifiers()
    {
        var now = DateTime.UtcNow;
        var severeLawKeys = _activePalaceLaws
            .Where(law => law.Polarity == PalaceLawPolarity.Severe)
            .Select(law => law.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (severeLawKeys.Count == 0)
        {
            return;
        }

        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "PalaceLaw" &&
            severeLawKeys.Contains(modifier.SourceKey) &&
            !modifier.IsConsumed))
        {
            modifier.Consume(now);
            _suspendedSevereLawModifierIds.Add(modifier.Id.Value);
        }
    }

    /// <summary>
    /// Reverses <see cref="SuspendActiveSevereLawModifiers"/> — called from
    /// <see cref="MoveToNextRoom"/> (leaving the room "Loi du Répit" suspended laws in) and
    /// <see cref="ExitMidRoom"/> (rolling back to before the suspension happened). A no-op
    /// once nothing is suspended.
    /// </summary>
    private void ResumeSuspendedSevereLawModifiers()
    {
        if (_suspendedSevereLawModifierIds.Count == 0)
        {
            return;
        }

        var suspendedIds = _suspendedSevereLawModifierIds.ToHashSet();
        foreach (var modifier in _runModifiers.Where(modifier => suspendedIds.Contains(modifier.Id.Value)))
        {
            modifier.Unconsume();
        }

        _suspendedSevereLawModifierIds.Clear();
    }

    private void ReplaceActiveRoomClimateLaws()
    {
        var replacedLawKeys = _runModifiers
            .Where(modifier =>
                modifier.Type == RunModifierType.RoomClimate &&
                modifier.SourceType == "PalaceLaw" &&
                !modifier.IsConsumed)
            .Select(modifier => modifier.SourceKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (replacedLawKeys.Length == 0)
            return;

        var replacedLawKeySet = replacedLawKeys.ToHashSet(StringComparer.Ordinal);
        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "PalaceLaw" &&
            replacedLawKeySet.Contains(modifier.SourceKey) &&
            !modifier.IsConsumed))
        {
            modifier.Consume(now);
        }

        _activePalaceLaws.RemoveAll(activeLaw => replacedLawKeySet.Contains(activeLaw.Key));
    }

    /// <summary>Basic attack skill key, excluded from "Loi de l'Oubli Partiel"'s draw
    /// per the SFD ("hors Frappe") — mirrors CombatSkillActionValidator's own constant.</summary>
    private const string BasicAttackSkillKey = "skill.basic.strike";

    /// <summary>
    /// "Loi de l'Oubli Partiel" (law.oubli-partiel): picks one random skill key from the
    /// team's full roster (any character, any skill except the basic attack) to become
    /// unusable for the rest of the floor. Deterministic from the run's seed. A no-op
    /// (leaves ForgottenSkillKey unset) when no eligible skill exists yet — e.g. a solo
    /// run whose only skill so far is the basic attack.
    /// </summary>
    private void PickForgottenSkill()
    {
        var eligible = (PlayerSnapshot?.Characters ?? [])
            .SelectMany(character => character.Skills)
            .Where(skill => skill.IsAvailableInCombat)
            .Select(skill => skill.SkillDefinitionKey)
            .Where(key => !string.Equals(key, BasicAttackSkillKey, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        if (eligible.Length == 0)
            return;

        var sample = DeterministicSampler.NextUnitInterval(Seed, Id.Value, CurrentRoomId.Value, FloorIndex);
        var index = (int)(sample * eligible.Length);
        if (index >= eligible.Length)
            index = eligible.Length - 1;

        ForgottenSkillKey = eligible[index];
    }

    /// <summary>
    /// Single entry point for ambient law promulgation (irréfusabilité — Compendium des Lois
    /// du Palais). Applies the Chapitre VIII majeure exclusivity (at most one active) and the
    /// explicit exclusion-pairs rule, then delegates to <see cref="ActivatePalaceLaw"/> and
    /// <see cref="EnforceCumulCap"/>. The Soupape rule (<see cref="ShouldForceCompliantPromulgation"/>)
    /// is the CALLER's responsibility when drawing which law to pass in — this method receives an
    /// already-drawn law and only rejects, it never re-rolls.
    /// </summary>
    /// <returns>
    /// <c>true</c> if the law is now active (including if it already was — idempotent),
    /// <c>false</c> if rejected by the majeure-exclusivity or exclusion-pairs rule, in which
    /// case the caller may draw a different law instead.
    /// </returns>
    public bool PromulgateLaw(PalaceLaw law)
    {
        ArgumentNullException.ThrowIfNull(law);

        if (Status == RunStatus.Resolved)
            throw new DomainException("Cannot promulgate a palace law on a closed run.");

        if (RetiredPalaceLaws.Contains(law.Key))
            return false;

        if (_activePalaceLaws.Any(activeLaw => activeLaw.Key == law.Key))
            return true;

        if (law.IsMajeure && _activePalaceLaws.Any(activeLaw => activeLaw.IsMajeure))
            return false;

        if (law.ExclusionKeys.Count > 0 &&
            _activePalaceLaws.Any(activeLaw => law.ExclusionKeys.Contains(activeLaw.Key)))
        {
            return false;
        }

        ActivatePalaceLaw(law);
        LastPromulgationFloorIndex = FloorIndex;
        EnforceCumulCap();

        return true;
    }

    /// <summary>
    /// Enforces the cumul cap: at most <c>1 + profondeur/2</c> (capped at 6) active laws,
    /// where "profondeur" is <see cref="CurrentRoomIndex"/>. Revokes the oldest active law
    /// (by <see cref="ActivePalaceLaw.AppliedAtUtc"/>) — excluding <see cref="ActivePalaceLaw.IsCumulExempt"/>
    /// (Chapitre IX room-linked) laws, which count toward neither the cap nor its enforcement —
    /// until the cap is respected.
    /// </summary>
    public void EnforceCumulCap()
    {
        var cap = Math.Min(6, 1 + CurrentRoomIndex / 2);
        var now = DateTime.UtcNow;

        while (_activePalaceLaws.Count(law => !law.IsCumulExempt) > cap)
        {
            var oldest = _activePalaceLaws
                .Where(law => !law.IsCumulExempt)
                .OrderBy(law => law.AppliedAtUtc)
                .First();

            foreach (var modifier in _runModifiers.Where(modifier =>
                modifier.SourceType == "PalaceLaw" &&
                modifier.SourceKey == oldest.Key &&
                !modifier.IsConsumed))
            {
                modifier.Consume(now);
            }

            _activePalaceLaws.Remove(oldest);
        }
    }

    /// <summary>
    /// Revokes one currently active Palace Law using "Déni permanent" — the player-triggered
    /// counterpart to <see cref="ReplaceActiveRoomClimateLaws"/>'s automatic replacement. Consumes
    /// every unconsumed <see cref="RunModifier"/> the law applied and removes it from
    /// <see cref="ActivePalaceLaws"/>, then starts the cooldown (<see cref="LawDenialCooldownRooms"/>).
    /// </summary>
    public void RemovePalaceLaw(string lawKey)
    {
        if (string.IsNullOrWhiteSpace(lawKey))
        {
            throw new DomainException("Law key is required.");
        }

        if (!LawDenialEnabled)
        {
            throw new DomainException("This run has no law-denial capability.");
        }

        if (!CanUseLawDenial)
        {
            throw new DomainException("Law denial is still on cooldown.");
        }

        if (!_activePalaceLaws.Any(law => law.Key == lawKey))
        {
            throw new DomainException($"No active palace law with key '{lawKey}'.");
        }

        if (RoomWeather.ModifierFor(CurrentRoomId.Value, _runModifiers) is { SourceType: "PalaceLaw" } weather
            && weather.SourceKey == lawKey)
            EnsureWeatherCanChange();

        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "PalaceLaw" &&
            modifier.SourceKey == lawKey &&
            !modifier.IsConsumed))
        {
            modifier.Consume(now);
        }

        _activePalaceLaws.RemoveAll(law => law.Key == lawKey);
        LawDenialLastUsedRoomIndex = CurrentRoomIndex;
    }

    /// <summary>
    /// Uses "Calice infini" — restores 50% of the target's max vitality, once per room
    /// (<see cref="CaliceInfiniCooldownRooms"/>). When a combat is active and a target
    /// combatant is given, heals that combatant (ally or protagonist) using its own
    /// <see cref="Combatant.EffectiveHealingBonusPercent"/>, mirroring item-based combat
    /// healing (e.g. "La tasse de thé"). Otherwise heals <see cref="PlayerState"/> out of
    /// combat using the run's <see cref="HealingBonusPercent"/>.
    /// </summary>
    public void UseCaliceInfini(Guid? targetCombatantId)
    {
        if (!CaliceInfiniEnabled)
        {
            throw new DomainException("This run has no Calice infini capability.");
        }

        if (!CanUseCaliceInfini)
        {
            throw new DomainException("Calice infini is still on cooldown.");
        }

        if (_activeTacticalCombat is not null && targetCombatantId is not null)
        {
            var target = _activeTacticalCombat.Allies
                .FirstOrDefault(a => a.Id.Value == targetCombatantId.Value);

            if (target is null)
            {
                throw new DomainException($"No ally combatant with id '{targetCombatantId.Value}'.");
            }

            if (!target.IsDefeated)
            {
                target.ApplyHeal(ApplyHealingBonus(
                    PercentOf(target.MaxVitality, 50),
                    target.EffectiveHealingBonusPercent));
            }
        }
        else
        {
            var healAmount = ApplyHealingBonus(PercentOf(PlayerState.MaxVitality, 50), HealingBonusPercent);
            if (healAmount > 0)
            {
                PlayerState.Heal(healAmount);
                CurrentHp = PlayerState.CurrentVitality;
            }
        }

        CaliceInfiniLastUsedRoomIndex = CurrentRoomIndex;
    }

    public void DebugClearActivePalaceLaws()
    {
        if (RoomWeather.ModifierFor(CurrentRoomId.Value, _runModifiers) is { SourceType: "PalaceLaw" })
            EnsureWeatherCanChange();

        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "PalaceLaw" &&
            !modifier.IsConsumed))
        {
            modifier.Consume(now);
        }

        _activePalaceLaws.Clear();
    }

    public void DebugClearActiveCurse()
    {
        var now = DateTime.UtcNow;

        foreach (var modifier in _runModifiers.Where(modifier =>
            modifier.SourceType == "Curse" &&
            !modifier.IsConsumed))
        {
            modifier.Consume(now);
        }

        _activeCurse = null;
    }

    private bool IsAtRoomEntrance => Status == RunStatus.Active && Mode == RunMode.Normal
        && !HasActiveCombat && CurrentRoom.State == RoomState.Active
        && CurrentRoom.CatalogBinding is not null && CurrentRoom.CurrentNodeId is null;

    public bool CanOpenEntranceMerchant => IsAtRoomEntrance && !HasPendingRewardOffer
        && !CurrentRoom.EntranceMerchantTraded
        && !CurrentRoom.Nodes.Any(node => node.EventType == NodeEventType.Merchant);

    public void OpenEntranceMerchant(RewardOfferId offerId)
    {
        if (!CanOpenEntranceMerchant)
            throw new DomainException("Le Comptoir n’est accessible qu’à l’entrée de la pièce.");
        SetPendingRewardOffer(offerId);
    }

    public void RecordEntranceMerchantTrade()
    {
        if (!IsAtRoomEntrance || !HasPendingRewardOffer || CurrentRoom.EntranceMerchantTraded)
            throw new DomainException("Le Comptoir n’est plus disponible.");
        CurrentRoom.RecordEntranceMerchantTrade();
    }

    public bool CanReceiveMerchantItem(RunItem item) =>
        FindInventoryStackFor(item) is { } stack
            ? stack.CanAddQuantity(item.Quantity)
            : RunItems.Count < RunItemCapacity;

    public void AddPurchasedMerchantItem(RunItem item)
    {
        item.RecordOrigin(new RunItemOrigin(RunItemOriginKind.Merchant, CurrentRoom.CatalogBinding?.DisplayName));
        if (!TryAddRunItem(item))
            throw new DomainException("La besace n’a plus de place pour cet article.");
    }

    public int SellMerchantItem(RunItemId id, int expectedPrice)
    {
        if (Status != RunStatus.Active || Mode != RunMode.Normal || HasActiveCombat || !HasPendingRewardOffer
            || (!IsAtRoomEntrance && (CurrentRoom.CurrentNodeId is not { } nodeId
                || CurrentRoom.GetNode(nodeId).EventType != NodeEventType.Merchant)))
            throw new DomainException("La revente nécessite un marchand dans une traversée normale.");

        SellHeldMerchantItem(id, expectedPrice);
        return expectedPrice;
    }

    private RunItem SellHeldMerchantItem(RunItemId id, int expectedPrice)
    {
        var item = RunItems.SingleOrDefault(item => item.Id == id);
        if (item is null || MerchantTrade.SalePrice(item) is not > 0)
            throw new DomainException("Cet objet ne peut plus être vendu.");

        var price = MerchantTrade.SalePrice(item);
        if (price != expectedPrice)
            throw new DomainException("Le prix de cet objet a changé.");
        item.ConsumeOne();
        if (item.Quantity == 0) _runItems.Remove(item);
        return item;
    }

    /// <summary>"Loi des Poches Cousues" (law.poches-cousues) out-of-combat consumable bonus, in percent.</summary>
    private const int ConsumablesRestrictedBonusPercent = 25;

    /// <summary>Uses the shared bag outside combat. Without a target, the protagonist remains the default.</summary>
    public (RunItemEffectType effectType, int amount, bool itemDepleted) UseItem(
        RunItemId itemId, Guid? targetCharacterId = null)
    {
        if (Status != RunStatus.Active)
            throw new DomainException("Cette traversée n’est pas active.");
        if (HasActiveCombat)
            throw new DomainException(
                "During tactical combat, items must be used through the tactical targeting action.");

        var item = _runItems.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException($"Item '{itemId.Value}' not found in run inventory.");

        if (item.EffectType == RunItemEffectType.GrantTeamSkillPoints)
        {
            throw new DomainException(
                "Permanent stat-point rewards are retired.");
        }

        if (!item.IsUsableOutsideCombat)
            throw new DomainException("Cet objet ne s’utilise pas comme un consommable hors combat.");

        if (item.EffectType == RunItemEffectType.RevivePercent)
            throw new DomainException(
                $"Item effect '{item.EffectType}' can only be used in combat, targeting a defeated ally.");

        var effectAmount = GetActiveModifiers(RunModifierType.ConsumablesRestrictedInCombat).Count > 0
            ? (int)Math.Round(item.EffectAmount * (1.0 + ConsumablesRestrictedBonusPercent / 100.0), MidpointRounding.AwayFromZero)
            : item.EffectAmount;

        if (item.IsButlerTea || item.IsGroupHeal)
        {
            if (HasPendingRewardOffer) throw new DomainException("Choisis d’abord ta récompense de combat.");
            if (item.IsOnGround) throw new DomainException("Ramasse cet objet avant de l’utiliser.");
            item.ConsumeOne();
            if (PlayerState.CurrentVitality > 0)
                ApplyItemEffectToPlayerState(item, effectAmount);
            foreach (var member in (PlayerSnapshot?.Characters ?? []).Skip(1).Where(member => member.CurrentVitality > 0))
                ApplyItemEffectToCompanion(member, item.EffectType, effectAmount);
            return (item.EffectType, effectAmount, item.Quantity == 0);
        }

        RunCharacterSnapshot? companion = null;
        if (targetCharacterId is { } characterId)
        {
            var party = PlayerSnapshot?.Characters.ToArray() ?? [];
            var index = Array.FindIndex(party, member => member.CharacterId == characterId);
            if (index < 0)
                throw new DomainException("Ce personnage ne fait pas partie de cette traversée.");
            if (index > 0)
            {
                companion = party[index];
                if (!item.CanTargetCompanionOutsideCombat)
                    throw new DomainException("Cet objet ne peut pas cibler un compagnon hors combat.");
                if (companion.CurrentVitality == 0)
                    throw new DomainException("Ce compagnon est K.O. Cet objet ne peut pas le ranimer.");
            }
        }

        // ConsumeOne validates a consumable-like type and a positive quantity.
        item.ConsumeOne();

        if (companion is not null)
            ApplyItemEffectToCompanion(companion, item.EffectType, effectAmount,HotelFinds.FlatMana(item));
        else
            ApplyItemEffectToPlayerState(item, effectAmount);

        var depleted = item.Quantity == 0;
        return (item.EffectType, effectAmount, depleted);
    }

    private static void ApplyItemEffectToCompanion(
        RunCharacterSnapshot companion, RunItemEffectType effect, int amount,int flatMana=0)
    {
        // Persistent companion resources are vitality and mana. Charge/guard and
        // condition/cleanse effects remain combat-side, not invented on the snapshot.
        var (heal, mana) = effect switch
        {
            RunItemEffectType.Heal => (amount, 0),
            RunItemEffectType.ManaRestore => (0, amount),
            RunItemEffectType.HealAndManaRestoreFlat => (amount,flatMana),
            RunItemEffectType.HealAndManaRestorePercent => (PercentOf(companion.StatBlock.MaxVitality, amount),
                PercentOf(companion.StatBlock.Mana, amount)),
            _ => (PercentOf(companion.StatBlock.MaxVitality, amount), 0)
        };
        companion.UpdateCurrentResources(
            (int)Math.Min(companion.StatBlock.MaxVitality, (long)companion.CurrentVitality + heal),
            (int)Math.Min(companion.StatBlock.Mana, (long)companion.CurrentMana + mana));
    }

    private void ApplyItemEffectToPlayerState(RunItem item, int effectAmount)
    {
        switch (item.EffectType)
        {
            case RunItemEffectType.Heal:
                PlayerState.Heal(ApplyHealingBonus(effectAmount, HealingBonusPercent));
                CurrentHp = PlayerState.CurrentVitality;
                break;

            case RunItemEffectType.Guard:
                PlayerState.GainGuard(effectAmount);
                break;

            case RunItemEffectType.ManaRestore:
                PlayerState.GainMana(effectAmount);
                break;

            case RunItemEffectType.ChargeRestore:
                PlayerState.GainCharge(effectAmount);
                break;

            case RunItemEffectType.HealAndManaRestoreFlat:
                PlayerState.Heal(effectAmount);CurrentHp=PlayerState.CurrentVitality;PlayerState.GainMana(HotelFinds.FlatMana(item));break;

            case RunItemEffectType.HealAndManaRestorePercent:
                var healAmount = ApplyHealingBonus(PercentOf(PlayerState.MaxVitality, effectAmount), HealingBonusPercent);
                if (healAmount > 0)
                {
                    PlayerState.Heal(healAmount);
                    CurrentHp = PlayerState.CurrentVitality;
                }

                var manaAmount = PercentOf(PlayerState.MaxMana, effectAmount);
                if (manaAmount > 0)
                {
                    PlayerState.GainMana(manaAmount);
                }
                break;

            // These four are combat-only in their secondary effect (dispelling a DoT stack,
            // applying Silence/Evasion) — those statuses don't exist outside combat, so only
            // the shared heal-percent component applies here. Mirrors UseTacticalItemCommandHandler's
            // ApplyEffect, minus the combat-only status application.
            case RunItemEffectType.HealPercent:
            case RunItemEffectType.ConditionalHealOrPoison:
            case RunItemEffectType.HealPercentAndCleanseDot:
            case RunItemEffectType.HealPercentAndSilence:
            case RunItemEffectType.HealPercentAndEvasion:
                var healPercentAmount = ApplyHealingBonus(PercentOf(PlayerState.MaxVitality, effectAmount), HealingBonusPercent);
                if (healPercentAmount > 0)
                {
                    PlayerState.Heal(healPercentAmount);
                    CurrentHp = PlayerState.CurrentVitality;
                }
                break;

            case RunItemEffectType.ForceWeatherOrage:
                ForceWeather(6, Math.Max(1, effectAmount), item.DefinitionKey);
                break;

            case RunItemEffectType.ForceWeatherAccalmie:
                ForceWeather(9, 1, item.DefinitionKey);
                break;

            case RunItemEffectType.RerollWeather:
                RerollCurrentWeather(item.DefinitionKey);
                break;

            case RunItemEffectType.GrantTeamSkillPoints:
                // Persistent progression is credited by the application handler.
                break;

            case RunItemEffectType.None:
            case RunItemEffectType.NextCombatGuard:
            case RunItemEffectType.NarrativeFragment:
            case RunItemEffectType.GrantTemporarySkill:
                // These effect types are not manually activatable from inventory.
                throw new DomainException(
                    $"Item effect '{item.EffectType}' cannot be triggered manually from inventory.");

            default:
                throw new DomainException(
                    $"Unsupported item effect type: '{item.EffectType}'.");
        }
    }

    /// <summary>Rounds <paramref name="value"/> * <paramref name="percent"/>% to the nearest int.</summary>
    private static int PercentOf(int value, int percent) => (int)Math.Round(value * (percent / 100.0));

    /// <summary>
    /// Scales a heal amount by an equipment-driven healing bonus (e.g. La tasse du
    /// majordome: +15%) — the run's own <see cref="HealingBonusPercent"/> for
    /// out-of-combat heals, or a specific combatant's <c>EffectiveHealingBonusPercent</c>.
    /// </summary>
    private static int ApplyHealingBonus(int amount, int healingBonusPercent)
        => (int)Math.Round(amount * (1.0 + healingBonusPercent / 100.0));

    // -----------------------------------------------------------------------
    // Rehydration (persistence restore)
    // -----------------------------------------------------------------------

    public RunSnapshotData? SnapshotData => _roomSnapshot is null
        ? null
        : new RunSnapshotData(
            _roomSnapshot.CurrentHp,
            _roomSnapshot.Attack,
            _roomSnapshot.Defense,
            _roomSnapshot.Speed,
            _roomSnapshot.MemoryFragments,
            _roomSnapshot.ActivePalaceLaws,
            _roomSnapshot.RunItemIds,
            _roomSnapshot.RunModifierIds);

    public RunStatus? PreSuspendStatus => _preSuspendStatus;

    public static Run Rehydrate(
        RunId id,
        Guid playerId,
        string seed,
        string generatorVersion,
        string markovMatrixVersion,
        RunStatus status,
        RoomId currentRoomId,
        CombatId? activeCombatId,
        RewardOfferId? pendingRewardOfferId,
        int maxHp,
        int currentHp,
        int attack,
        int defense,
        int speed,
        int focus,
        DateTimeOffset startedAt,
        DateTimeOffset? endedAt,
        DateTimeOffset? savedAt,
        int currentRoomIndex,
        IEnumerable<Room> rooms,
        IEnumerable<string> memoryFragments,
        IEnumerable<ActivePalaceLaw> activePalaceLaws,
        RunStatus? preSuspendStatus,
        RunSnapshotData? snapshot,
        PlayerRuntimeState? playerState = null,
        IEnumerable<RunItem>? runItems = null,
        IEnumerable<RunModifier>? runModifiers = null,
        RunPlayerSnapshot? playerSnapshot = null,
        ActiveCurse? activeCurse = null,
        int runItemCapacity = DefaultRunItemCapacity,
        IReadOnlyDictionary<string, int>? typedDamageReductions = null,
        int hitChanceBonusPercent = 0,
        int dotDurationReductionPercent = 0,
        int dotDamageReductionPercent = 0,
        int magicDamageBonusPercent = 0,
        int magicDamageReductionPercent = 0,
        int criticalChanceBonusPercent = 0,
        int guardBonusPercent = 0,
        int dotDamageBonusPercent = 0,
        bool journalEnabled = false,
        IEnumerable<RunJournalEntry>? journalEntries = null,
        bool lawDenialEnabled = false,
        int? lawDenialLastUsedRoomIndex = null,
        bool himLitProtectionEnabled = false,
        int healingBonusPercent = 0,
        bool caliceInfiniEnabled = false,
        int? caliceInfiniLastUsedRoomIndex = null,
        int magicAttack = 0,
        int magicDefense = 0,
        int? lastPromulgationFloorIndex = null,
        string? forgottenSkillKey = null,
        IEnumerable<Guid>? suspendedSevereLawModifierIds = null,
        Combats.Tactical.TacticalCombat? activeTacticalCombat = null,
        EmotionalAffinityMatrixSnapshot? emotionalAffinityMatrix = null,
        RunOutcome? outcome = null,
        long revision = 0,
        TechnicalRecoveryState technicalRecoveryState = TechnicalRecoveryState.None,
        RunMode mode = RunMode.Normal,
        ExplorationMode explorationMode = default)
    {
        var firstRoom = rooms.First();

        var run = new Run(id, playerId, seed, generatorVersion, markovMatrixVersion, status, firstRoom, startedAt, maxHp, currentHp, attack, defense, speed, focus, currentRoomIndex, activeCombatId, pendingRewardOfferId, runItemCapacity, typedDamageReductions, hitChanceBonusPercent, dotDurationReductionPercent, dotDamageReductionPercent, dotDamageBonusPercent, magicDamageBonusPercent, magicDamageReductionPercent, criticalChanceBonusPercent, guardBonusPercent, journalEnabled, lawDenialEnabled, lawDenialLastUsedRoomIndex, himLitProtectionEnabled, healingBonusPercent, caliceInfiniEnabled, caliceInfiniLastUsedRoomIndex, magicAttack, magicDefense, lastPromulgationFloorIndex, forgottenSkillKey, emotionalAffinityMatrix, outcome, revision, technicalRecoveryState, mode, explorationMode);
        foreach (var room in rooms.Skip(1))
        {
            run._rooms.Add(room);
        }

        run.CurrentRoomId = currentRoomId;
        run.EndedAt = endedAt;
        run.SavedAt = savedAt;
        run._preSuspendStatus = preSuspendStatus;
        run._memoryFragments.AddRange(memoryFragments);
        run._journalEntries.AddRange(journalEntries ?? []);
        run._activePalaceLaws.AddRange(activePalaceLaws.Where(law => !RetiredPalaceLaws.Contains(law.Key)));
        run._activeCurse = activeCurse;

        if (snapshot is not null)
        {
            run._roomSnapshot = new RunSnapshot(
                snapshot.CurrentHp,
                snapshot.Attack,
                snapshot.Defense,
                snapshot.Speed,
                snapshot.MemoryFragments,
                snapshot.ActivePalaceLaws.Where(law => !RetiredPalaceLaws.Contains(law.Key)).ToArray(),
                snapshot.RunItemIds ?? [],
                snapshot.RunModifierIds ?? []);
        }

        run._activeTacticalCombat = activeTacticalCombat;
        activeTacticalCombat?.BindHallSconces(run.CurrentRoom);

        if (runItems is not null)
        {
            run._runItems.AddRange(runItems);
        }

        if (runModifiers is not null)
        {
            run._runModifiers.AddRange(runModifiers.Where(modifier => !RetiredPalaceLaws.Contains(modifier.SourceKey)));
        }

        if (suspendedSevereLawModifierIds is not null)
        {
            run._suspendedSevereLawModifierIds.AddRange(suspendedSevereLawModifierIds);
        }

        run._playerSnapshot = playerSnapshot;

        run.PlayerState = playerState ?? PlayerRuntimeState.Create(
            maxVitality: maxHp,
            skills: CreateDefaultPlayerSkills(),
            currentVitality: currentHp);

        return run;
    }

    public sealed record RunSnapshotData(
        int CurrentHp,
        int Attack,
        int Defense,
        int Speed,
        string[] MemoryFragments,
        ActivePalaceLaw[] ActivePalaceLaws,
        Guid[]? RunItemIds = null,
        Guid[]? RunModifierIds = null);

    /// <summary>
    /// Legacy result shape for callers of the transition. No currency is deducted at floor end.
    /// </summary>
    public readonly record struct FloorEndModifierConsumptionResult(bool PreteurClawbackDue)
    {
        public static readonly FloorEndModifierConsumptionResult None = new(false);
    }
}
