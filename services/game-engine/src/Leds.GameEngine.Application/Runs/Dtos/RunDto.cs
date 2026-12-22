using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.Events.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Dtos;

/// <param name="CurrentRoomIndex">
/// Zero-based position of the current room in the infinite run sequence.
/// Threshold room = 0. Incremented by MoveToNextRoom (future).
/// </param>
/// <param name="CurrentRoomNumber">
/// One-based room number for player display ("Salle 1", "Salle 2", …).
/// Always equals <c>CurrentRoomIndex + 1</c>. Display-only — do not use for game logic.
/// </param>
/// <param name="CanResume">
/// <c>true</c> when the run is in <see cref="RunStatus.Suspended"/> state and can be resumed.
/// </param>
/// <param name="SavedAt">
/// The timestamp at which the player saved and exited the run. <c>null</c> if never suspended.
/// </param>
/// <param name="AbandonedAt">
/// The timestamp at which the run was resolved with <see cref="RunOutcome.Abandon"/>.
/// Equals <c>EndedAt</c> on the domain object. <c>null</c> for non-abandoned runs.
/// </param>
public sealed record RunDto(
    Guid Id,
    Guid PlayerId,
    string Seed,
    string GeneratorVersion,
    string MarkovMatrixVersion,
    string Status,
    int CurrentDepth,
    Guid? ActiveCombatId,
    Guid? PendingRewardOfferId,
    RoomDto CurrentRoom,
    IReadOnlyCollection<RoomDto> Rooms,
    IReadOnlyCollection<ActivePalaceLawDto> ActivePalaceLaws,
    IReadOnlyCollection<RunItemDto> InventoryItems,
    int RunItemCapacity,
    int CurrentRoomIndex,
    int CurrentRoomNumber,
    bool CanResume,
    DateTimeOffset? SavedAt,
    DateTimeOffset? AbandonedAt,
    PlayerRuntimeStateDto? PlayerState,
    IReadOnlyCollection<RunModifierDto>? ActiveModifiers = null,
    RunPartySnapshotDto? Party = null,
    bool JournalEnabled = false,
    IReadOnlyCollection<RunJournalEntryDto>? JournalEntries = null,
    bool LawDenialEnabled = false,
    bool CanUseLawDenial = false,
    bool CaliceInfiniEnabled = false,
    bool CanUseCaliceInfini = false,
    string? Outcome = null,
    long Revision = 0,
    string TechnicalRecoveryState = "None",
    string ProgressionMode = "Standard",
    string? StoryDifficulty = null,
    int? DifficultyLevel = null,
    StoryRunOverlayDto? Story = null,
    string Mode = "Normal",
    int EnemyRoomStatBonusPercent = 0,
    Guid? DeveloperSourceRunId = null,
    Palace.PalaceView? Ambience = null,
    ResolvedNodeEventOutcomeDto? HallCrackedTrayOutcome = null,
    HallCrackedTrayBenefitsDto? HallCrackedTrayBenefits = null,
    string ExplorationMode = "legacyNode",
    Guid? SpatialMerchantAttemptId = null)
{
    public bool SpatialMerchantEnabled => Spatial.SpatialRunHallMerchant.OpenInHall;

    public static RunDto FromDomain(Run run)
    {
        var weather = RoomWeather.ModifierFor(run.CurrentRoomId.Value, run.RunModifiers);
        var activeModifiers = run.RunModifiers
            .Where(m => !m.IsConsumed && m.Type is not RunModifierType.ThresholdLanternCharge
                and not RunModifierType.ThresholdLanternReveal)
            .Where(m => m.Type != RunModifierType.RoomClimate || (m.Id == weather?.Id && m.Value > 0))
            .Select(RunModifierDto.FromDomain)
            .ToArray();

        var merchantAttempt = run.GetSpatialMerchantIntent()?.AttemptId;
        var currentRoomDto = RoomDto.FromDomain(run.CurrentRoom, run.RunModifiers, run.GroundItems)
            with
            {
                CanOpenEntranceMerchant = run.CanOpenEntranceMerchant,
                CanUseHallExitRest = run.CanUseHallExitRest,
                HallExitGuard = !run.HasHallExitGuard ? null : run.MustDefeatHallExitGuard ? "Waiting" : "Defeated",
                HallTreasures = run.VisibleHallTreasureNodeIds()
                    .Select(id => new HallTreasureDto(id.Value, run.CanClaimHallTreasure(id))).ToArray()
            };

        var party = RunPartySnapshotDto.FromDomain(run.PlayerSnapshot, run.PlayerState, run.OwnedRunItems);
        return new RunDto(
            run.Id.Value,
            run.PlayerId,
            run.Seed,
            run.GeneratorVersion,
            run.MarkovMatrixVersion,
            run.Status.ToString(),
            run.CurrentDepth,
            run.ActiveCombatId?.Value,
            merchantAttempt.HasValue ? null : run.PendingRewardOfferId?.Value,
            currentRoomDto,
            new[] { currentRoomDto },
            run.ActivePalaceLaws.Where(law => !law.IsConsumed).Select(ActivePalaceLawDto.FromDomain).ToArray(),
            run.RunItems.Select(RunItemDto.FromDomain).ToArray(),
            run.RunItemCapacity,
            run.CurrentRoomIndex,
            run.CurrentRoomIndex + 1,
            CanResume: run.Status == RunStatus.Suspended,
            SavedAt: run.SavedAt,
            AbandonedAt: run.Outcome == RunOutcome.Abandon ? run.EndedAt : null,
            PlayerState: PlayerRuntimeStateDto.FromDomain(run),
            ActiveModifiers: activeModifiers.Length > 0 ? activeModifiers : null,
            Party: party,
            JournalEnabled: run.JournalEnabled,
            JournalEntries: run.JournalEntries.Select(RunJournalEntryDto.FromDomain).ToArray(),
            LawDenialEnabled: run.LawDenialEnabled,
            CanUseLawDenial: run.CanUseLawDenial,
            CaliceInfiniEnabled: run.CaliceInfiniEnabled,
            CanUseCaliceInfini: run.CanUseCaliceInfini,
            Outcome: run.Outcome?.ToString(),
            Revision: run.Revision,
            TechnicalRecoveryState: run.TechnicalRecoveryState.ToString(),
            ProgressionMode: run.ProgressionMode.ToString(),
            StoryDifficulty: run.StoryDifficulty?.ToString(),
            DifficultyLevel: run.DifficultyLevel?.Value,
            Story: run.StoryOverlay is null ? null : StoryRunOverlayDto.FromDomain(run.StoryOverlay),
            Mode: run.Mode.ToString(),
            EnemyRoomStatBonusPercent: EnemyRoomProgression.StatBonusPercent(
                run.Mode == RunMode.Normal ? run.CurrentRoomIndex : 0),
            DeveloperSourceRunId: DevTools.DeveloperHallTraining.SourceRunId(run),
            Ambience: Palace.PalaceLife.Project(run, party),
            HallCrackedTrayOutcome: run.CurrentRoom is { State: RoomState.NodeResolved, CurrentResolvedNode: { } node }
                && HallCrackedTray.IsNode(node)
                    ? ResolvedNodeEventOutcomeDto.FromResult(node, HallCrackedTray.Describe(node))
                    : null,
            HallCrackedTrayBenefits: HallCrackedTrayBenefitsDto.FromDomain(run),
            ExplorationMode: run.ExplorationMode == Domain.Runs.ExplorationMode.Spatial ? "spatial" : "legacyNode",
            SpatialMerchantAttemptId: merchantAttempt);
    }
}

public sealed record HallCrackedTrayBenefitsDto(
    int DeferredShards,
    int BonusDamagePercent,
    bool ButlerProtectionPending,
    bool EscortFavorPending)
{
    public static HallCrackedTrayBenefitsDto? FromDomain(Run run)
    {
        if (run.Mode != RunMode.Normal || run.Status == RunStatus.Resolved)
            return null;

        var markers = run.MemoryFragments;
        var deferred = markers.Contains(ServantRelationship.PassageConfirmed) ? 0 : HallCrackedTrayEffects.DeferredPalaceShards(run);
        var damage = markers.Contains(HallCrackedTrayEffects.Help) ? HallCrackedTrayEffects.HelpDamagePercent : 0;
        var butler = markers.Contains(HallCrackedTrayEffects.Watch) && !markers.Contains(HallCrackedTrayEffects.WatchConsumed);
        var escort = markers.Contains(HallCrackedTrayEffects.Report) && !markers.Contains(HallCrackedTrayEffects.ReportConsumed);
        return deferred > 0 || damage > 0 || butler || escort ? new(deferred, damage, butler, escort) : null;
    }
}

public sealed record StoryRunOverlayDto(
    string? SequenceKey,
    string? SequenceVersion,
    string? StepKey,
    string? CheckpointKey)
{
    public static StoryRunOverlayDto FromDomain(StoryRunOverlay overlay) => new(
        overlay.SequenceKey,
        overlay.SequenceVersion,
        overlay.StepKey,
        overlay.CheckpointKey);
}

public sealed record RunJournalEntryDto(
    int RoomIndex,
    int RoomNumber,
    string? RoomDisplayName,
    string Text)
{
    public static RunJournalEntryDto FromDomain(RunJournalEntry entry) => new(
        entry.RoomIndex,
        entry.RoomIndex + 1,
        entry.RoomDisplayName,
        entry.Text);
}

public sealed record RunModifierDto(
    Guid Id,
    string Type,
    double Value,
    string Duration,
    string SourceType,
    string SourceKey)
{
    public static RunModifierDto FromDomain(RunModifier modifier) => new(
        modifier.Id.Value,
        modifier.Type.ToString(),
        modifier.Value,
        modifier.Duration.ToString(),
        modifier.SourceType,
        modifier.SourceKey);
}

public sealed record RunItemDto(
    Guid Id,
    string DefinitionKey,
    string DisplayName,
    string Description,
    string Type,
    string Rarity,
    int Quantity,
    string EffectType,
    int EffectAmount,
    bool IsUsable = false,
    bool IsContainer = false,
    int? ContainerCapacity = null,
    bool IsLiquid = false,
    string? ContainedLiquidDefinitionKey = null,
    int TacticalRange = 1,
    string TacticalAreaShape = "Single",
    bool RequiresLineOfSight = false,
    // Weapon/Accessory/Relic, or null when this Type isn't equippable at all — same
    // CatalogRunItemMapper.MapEquipSlot authority as the catalog item listing and the
    // actual equip command, so the frontend never re-derives it.
    string? EquipSlot = null,
    bool CanTargetCompanionOutsideCombat = false,
    RunItemOriginDto? Origin = null)
{
    public static RunItemDto FromDomain(RunItem item) => new(
        item.Id.Value,
        item.DefinitionKey,
        item.DisplayName,
        item.Description,
        item.Type.ToString(),
        item.Rarity.ToString(),
        item.Quantity,
        item.EffectType.ToString(),
        item.EffectAmount,
        item.IsUsable,
        item.IsContainer,
        item.ContainerCapacity,
        item.IsLiquid,
        item.ContainedLiquidDefinitionKey,
        item.TacticalRange,
        item.TacticalAreaShape,
        item.RequiresLineOfSight,
        CatalogRunItemMapper.MapEquipSlot(item.Type, item.UsageMode),
        item.CanTargetCompanionOutsideCombat,
        RunItemOriginDto.FromDomain(item.Origin));
}
