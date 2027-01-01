using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Ce qu'un combattant a encaissé.</summary>
public sealed record TacticalImpactDto(
    Guid CombatantId,
    /// <summary>Vitalité perdue. Négative pour un soin.</summary>
    int VitalityDelta,
    bool Defeated,
    /// <summary>La précision de l'attaquant a échoué.</summary>
    bool Missed = false,
    /// <summary>
    /// Ce que la Garde a encaissé à la place de la vitalité. Un coup entièrement absorbé laisse
    /// <see cref="VitalityDelta"/> à zéro — sans ce champ, il serait aussi indistinguable d'une
    /// action sans effet que ne l'est un coup manqué, mais avec la mauvaise cause affichée
    /// (rien ne dirait que la Garde a fait son travail).
    /// </summary>
    int GuardAbsorbed = 0,
    /// <summary>
    /// "Weak", "Resistant" ou "Immune" — le résultat du système faiblesse/résistance
    /// (voir DamageCalculator/EmotionalTypeProfileProvider), cross-référencé depuis les
    /// entrées de journal WeaknessHit/ResistedHit/ImmuneHit (TacticalImpactRecorder.Diff).
    /// Null quand l'effet fut neutre (ni faiblesse, ni résistance, ni immunité).
    /// </summary>
    string? Effectiveness = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int GuardGranted = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TacticalAppliedEffectDto>? AppliedEffects = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    TacticalPeriodicEffectDto? PeriodicEffect = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatantStatusEffectDto>? PeriodicEffectsAfter = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatantStatusEffectDto>? PeriodicEffectsBefore = null,
    /// <summary>Full non-vitality list after this impact (null = unchanged, empty = cleared).</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatantStatusEffectDto>? NonVitalityEffectsAfter = null,
    /// <summary>Full non-vitality list just before this impact, for reconstructing replay start.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<CombatantStatusEffectDto>? NonVitalityEffectsBefore = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? MaxVitalityBefore = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? MaxVitalityAfter = null,
    /// <summary>A temporary capacity grant or clamp changes HP, but is not a heal or attack.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool VitalityCapacityOnly = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<Guid>? SharedProtectionFor = null,
    /// <summary>A landed critical hit confirmed by the resolver, including hits absorbed by Guard.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Critical = false,
    /// <summary>La précision aurait suffi sans l'esquive de la cible.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Dodged = false,
    [property: System.Text.Json.Serialization.JsonIgnore]
    TacticalDamageCredit? DamageCredit = null,
    /// <summary>Resolved shield and reflected-contact cues; they never add a damage event.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TacticalReflectionCueDto>? ReflectionCues = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool FireAbsorbed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool LightningMarkConsumed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool GuardBypassed = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool EarthMarkBurst = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool GuardFractured = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int ManaRestored = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool MinaDeepWound = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int VitalityRestored = 0);

public sealed record TacticalReflectionCueDto(string Kind, string Phase, Guid OtherId);

public sealed record TacticalDamageCredit(Guid SourceId, string SkillKey, string SkillName);

public sealed record TacticalPeriodicEffectDto(string Name, IReadOnlyList<Guid> SourceIds,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? EffectKey = null);

public sealed record TacticalAppliedEffectDto(string Key, string Name, string Kind);

public sealed record MinaDetonationDto(Guid TargetId, string Kind);

public sealed record EnemySkillCooldownDto(int Remaining, int Total);

/// <summary>An authoritative action or periodic effect, replayed by the client in order.</summary>
public sealed record TacticalCombatEventDto(
    string Kind,
    Guid ActorId,
    string ActorName,
    string? SkillKey,
    string? SkillName,
    Guid? TargetId,
    IReadOnlyList<TacticalImpactDto> Impacts,
    string? Rank = null,
    string? PreviousRank = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? Options = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<AllyRedirectDto>? AllyRedirects = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? AllyProtectorId = null,
    /// <summary>Optional presentation cue; never changes the targets or impacts of the action.</summary>
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Visual = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? DelayedRiposteProtectedId = null,
    // Snapshot while the enemy is choosing, not after its chosen action starts a new cooldown.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyDictionary<string, EnemySkillCooldownDto>? OptionCooldowns = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? SpawnedId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool Automatic = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool CounterGuardExpired = false,
    // Source of truth for the floor telegraph, not a reconstruction from the chosen target.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    SentinelSealDto? SentinelSeal = null,
    // A ground impact can occur even when the entire rank is empty or takes no damage.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<string>? GroundRanks = null,
    // Confirmed detonations, never inferred from displayed names or an applied fuse.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<MinaDetonationDto>? MinaDetonations = null,
    // Intended targets selected before the action resolves; independent of hits and redirects.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<Guid>? ThreatenedTargetIds = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool SecondOpeningExpired = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<HeroicCombatCueDto>? HeroicCues = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? WatcherPullSourceId = null,
    // The hall changed on this action, at the confirmed impact on this fighter.
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? HallSconcesExtinguishedBy = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TacticalRankChangeDto>? RankChanges = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Guid? MinaSupportId = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int StrikeNumber = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    int StrikeTotal = 0,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool MinaWindEcho = false)
{
    public const string TurnKind = "Turn";
    public const string MoveKind = "Move";
    public const string SkillKind = "Skill";
    public const string ItemKind = "Item";
    public const string TickKind = "Tick";
    public const string AllyKind = "Ally";

    // A playback boundary, not a skill, impact or extra simulation step.
    public static TacticalCombatEventDto Turn(Guid actorId, string actorName) =>
        new(TurnKind, actorId, actorName, null, null, null, []);

    public static TacticalCombatEventDto Ally(Guid actorId, string actorName, string allyName, Guid targetId, Guid protectorId) =>
        new(AllyKind, actorId, actorName, null, allyName, targetId, [], AllyProtectorId: protectorId);

    public static TacticalCombatEventDto Move(
        Guid actorId, string actorName, SideBattleRank? rank = null, SideBattleRank? previousRank = null) =>
        new(MoveKind, actorId, actorName, null, null, null, [],
            rank is { } destination ? SideBattleRanks.WireName(destination) : null,
            previousRank is { } origin ? SideBattleRanks.WireName(origin) : null);

    public static TacticalCombatEventDto Skill(
        Guid actorId, string actorName, string skillKey, string skillName, Guid targetId,
        IReadOnlyList<TacticalImpactDto> impacts, IReadOnlyList<string>? options = null,
        IReadOnlyList<AllyRedirectDto>? allyRedirects = null, string? visual = null) =>
        new(SkillKind, actorId, actorName, skillKey, skillName, targetId, impacts, Options: options,
            AllyRedirects: allyRedirects, Visual: visual);

    public static TacticalCombatEventDto Item(
        Guid actorId, string actorName, string itemKey, string itemName, Guid targetId,
        IReadOnlyList<TacticalImpactDto> impacts) =>
        new(ItemKind, actorId, actorName, itemKey, itemName, targetId, impacts);

    public static TacticalCombatEventDto Tick(
        Guid combatantId, string combatantName, IReadOnlyList<TacticalImpactDto> impacts) =>
        new(TickKind, combatantId, combatantName, null, null, combatantId, impacts);
}

/// <summary>Actual change of recipient decided by the combat engine.</summary>
public sealed record AllyRedirectDto(
    Guid ProtectedId,
    Guid ProtectorId,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    string? Kind = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<TacticalRankChangeDto>? RankChanges = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    int? DelayedRiposteTriggerRound = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool IsDamageCancelled = false,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    bool IsHeroicCounterGuard = false);

public sealed record HeroicCombatCueDto(string Key, Guid TargetId);

public sealed record TacticalRankChangeDto(Guid CombatantId, string PreviousRank, string Rank)
{
    public static TacticalRankChangeDto FromDomain(TacticalCombat.CounterGuardRankChange change) =>
        new(change.CombatantId, SideBattleRanks.WireName(change.Previous), SideBattleRanks.WireName(change.Rank));
}
