using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using System.Text.Json;
using System.Text.Json.Serialization;
using Leds.GameEngine.Domain.Dialogue;
using Leds.GameEngine.Domain.Knowledge;
using Leds.GameEngine.Domain.Npcs;
using Leds.GameEngine.Domain.Protocol;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.Infrastructure.Persistence.Mappers;

public static class RunPersistenceMapper
{
    // -----------------------------------------------------------------------
    // Domain → Entity
    // -----------------------------------------------------------------------

    public static RunEntity ToEntity(Run run)
    {
        var entity = new RunEntity
        {
            Id = run.Id.Value,
            PlayerId = run.PlayerId,
            Mode = run.Mode.ToString(),
            ExplorationMode = (int)run.ExplorationMode,
            Status = run.Status.ToString(),
            Outcome = run.Outcome?.ToString(),
            Revision = run.Revision,
            TechnicalRecoveryState = run.TechnicalRecoveryState.ToString(),
            ProgressionMode = run.ProgressionMode.ToString(),
            StoryDifficulty = run.StoryDifficulty?.ToString(),
            DifficultyLevel = run.DifficultyLevel?.Value,
            StorySequenceKey = run.StoryOverlay?.SequenceKey,
            StorySequenceVersion = run.StoryOverlay?.SequenceVersion,
            StoryStepKey = run.StoryOverlay?.StepKey,
            StoryCheckpointKey = run.StoryOverlay?.CheckpointKey,
            Seed = run.Seed,
            GeneratorVersion = run.GeneratorVersion,
            MarkovMatrixVersion = run.MarkovMatrixVersion,
            EmotionalAffinityMatrixVersion = run.EmotionalAffinityMatrix.Version,
            EmotionalAffinityMatrixJson = JsonSerializer.Serialize(run.EmotionalAffinityMatrix.Rules),
            CurrentRoomId = run.CurrentRoomId.Value,
            CurrentRoomIndex = run.CurrentRoomIndex,
            ActiveCombatId = run.ActiveCombatId?.Value,
            PendingRewardOfferId = run.PendingRewardOfferId?.Value,
            MaxHp = run.MaxHp,
            CurrentHp = run.CurrentHp,
            Attack = run.Attack,
            Defense = run.Defense,
            Speed = run.Speed,
            Focus = run.Focus,
            MagicAttack = run.MagicAttack,
            MagicDefense = run.MagicDefense,
            RunItemCapacity = run.RunItemCapacity,
            TypedDamageReductionsJson = run.TypedDamageReductions.Count > 0
                ? JsonSerializer.Serialize(run.TypedDamageReductions)
                : null,
            HitChanceBonusPercent = run.HitChanceBonusPercent,
            DotDurationReductionPercent = run.DotDurationReductionPercent,
            DotDamageReductionPercent = run.DotDamageReductionPercent,
            DotDamageBonusPercent = run.DotDamageBonusPercent,
            MagicDamageBonusPercent = run.MagicDamageBonusPercent,
            MagicDamageReductionPercent = run.MagicDamageReductionPercent,
            CriticalChanceBonusPercent = run.CriticalChanceBonusPercent,
            GuardBonusPercent = run.GuardBonusPercent,
            JournalEnabled = run.JournalEnabled,
            LawDenialEnabled = run.LawDenialEnabled,
            LawDenialLastUsedRoomIndex = run.LawDenialLastUsedRoomIndex,
            LastPromulgationFloorIndex = run.LastPromulgationFloorIndex,
            ForgottenSkillKey = run.ForgottenSkillKey,
            SuspendedSevereLawModifierIdsJson = run.SuspendedSevereLawModifierIds.Count > 0
                ? JsonSerializer.Serialize(run.SuspendedSevereLawModifierIds)
                : null,
            HimLitProtectionEnabled = run.HimLitProtectionEnabled,
            HealingBonusPercent = run.HealingBonusPercent,
            CaliceInfiniEnabled = run.CaliceInfiniEnabled,
            CaliceInfiniLastUsedRoomIndex = run.CaliceInfiniLastUsedRoomIndex,
            StartedAtUtc = run.StartedAt.UtcDateTime,
            EndedAtUtc = run.EndedAt?.UtcDateTime,
            SavedAtUtc = run.SavedAt?.UtcDateTime,
            PreSuspendStatus = run.PreSuspendStatus?.ToString(),
            ActiveNpcKey = run.ActiveNpcKey,
            NpcRelationshipsJson = SerializeNpcRelationships(run.NpcRelationships),
            KnowledgeEntriesJson = SerializeKnowledgeEntries(run.KnowledgeEntries),
            AmbientConversationStatesJson = SerializeAmbientConversationStates(run.AmbientConversationStates),
            CreatedAtUtc = run.StartedAt.UtcDateTime,
            UpdatedAtUtc = DateTime.UtcNow,
            Rooms = run.Rooms.Select(room => ToEntity(room, run.Id.Value)).ToList(),
            MemoryFragments = run.MemoryFragments
                .Select((key, index) => new RunMemoryFragmentEntity
                {
                    Id = Guid.NewGuid(),
                    RunId = run.Id.Value,
                    FragmentKey = key,
                    Order = index
                })
                .ToList(),
            JournalEntries = run.JournalEntries
                .Select((entry, index) => new RunJournalEntryEntity
                {
                    Id = Guid.NewGuid(),
                    RunId = run.Id.Value,
                    RoomIndex = entry.RoomIndex,
                    RoomDisplayName = entry.RoomDisplayName,
                    Text = entry.Text,
                    Order = index
                })
                .ToList(),
            ActivePalaceLaws = run.ActivePalaceLaws
                .Select(law => new RunActivePalaceLawEntity
                {
                    Id = law.LawId.Value,
                    RunId = run.Id.Value,
                    LawId = law.LawId.Value,
                    Key = law.Key,
                    Name = law.Name,
                    Version = law.Version,
                    Domains = string.Join(",", law.Domains.Select(d => d.ToString())),
                    DisplayName = law.DisplayName,
                    Description = law.Description,
                    Duration = law.Duration,
                    AppliedAtUtc = law.AppliedAtUtc,
                    ExpiresAtRoomId = law.ExpiresAtRoomId,
                    ConsumedAtUtc = law.ConsumedAtUtc,
                    Rarity = law.Rarity,
                    Polarity = law.Polarity,
                    IsMajeure = law.IsMajeure,
                    RoomKey = law.RoomKey,
                    IsCumulExempt = law.IsCumulExempt
                })
                .ToList(),
            ActiveCurses = run.ActiveCurse is not null
                ? [ToActiveCurseEntity(run.ActiveCurse, run.Id.Value)]
                : [],
            ActiveCombat = run.ActiveTacticalCombat is not null
                ? TacticalCombatPersistenceMapper.ToEntity(run.ActiveTacticalCombat, run.Id.Value)
                : null,
            PlayerState = PlayerRuntimeStatePersistenceMapper.ToEntity(run.PlayerState, run.Id.Value),
            InventoryItems = run.PersistedRunItems.Select(item => new RunItemEntity
            {
                Id = item.Id.Value,
                RunId = run.Id.Value,
                DefinitionKey = item.DefinitionKey,
                DefinitionVersion = item.DefinitionVersion,
                DisplayName = item.DisplayName,
                Description = item.Description,
                NarrativeText = item.NarrativeText,
                Type = item.Type.ToString(),
                Rarity = item.Rarity.ToString(),
                Category = item.Category,
                Quantity = item.Quantity,
                MaxStack = item.MaxStack,
                UsageMode = item.UsageMode,
                Lifecycle = item.Lifecycle,
                EffectType = item.EffectType.ToString(),
                EffectAmount = item.EffectAmount,
                EffectSummary = item.EffectSummary,
                IsUsableInCombat = item.IsUsableInCombat,
                IsUsableOutsideCombat = item.IsUsableOutsideCombat,
                SourceRewardOptionId = item.SourceRewardOptionId,
                OriginKind = item.Origin?.Kind.ToString(),
                OriginRoomName = item.Origin?.RoomName,
                OriginActorName = item.Origin?.ActorName,
                CreatedAtUtc = item.CreatedAtUtc,
                IsContainer = item.IsContainer,
                ContainerCapacity = item.ContainerCapacity,
                IsLiquid = item.IsLiquid,
                ContainedLiquidDefinitionKey = item.ContainedLiquidDefinitionKey,
                TacticalRange = item.TacticalRange,
                TacticalAreaShape = item.TacticalAreaShape,
                RequiresLineOfSight = item.RequiresLineOfSight,
                GroundRoomId = item.GroundRoomId
            }).ToList(),
            RunModifiers = run.RunModifiers.Select(m => new RunModifierEntity
            {
                Id = m.Id.Value,
                RunId = run.Id.Value,
                Type = m.Type.ToString(),
                Value = m.Value,
                Duration = m.Duration.ToString(),
                SourceType = m.SourceType,
                SourceKey = m.SourceKey,
                CreatedAtUtc = m.CreatedAtUtc,
                ConsumedAtUtc = m.ConsumedAtUtc,
                ValueMode = m.ValueMode,
                StackPolicy = m.StackPolicy,
                ExpiresAtRoomId = m.ExpiresAtRoomId,
                ExpiresAtCombatId = m.ExpiresAtCombatId
            }).ToList(),
            PlayerSnapshot = run.PlayerSnapshot is not null
                ? ToPlayerSnapshotEntity(run.PlayerSnapshot, run.Id.Value)
                : null
        };

        var snapshot = run.SnapshotData;
        if (snapshot is not null)
        {
            entity.SnapshotCurrentHp = snapshot.CurrentHp;
            entity.SnapshotAttack = snapshot.Attack;
            entity.SnapshotDefense = snapshot.Defense;
            entity.SnapshotSpeed = snapshot.Speed;
            entity.SnapshotMemoryFragments = JsonSerializer.Serialize(snapshot.MemoryFragments);
            entity.SnapshotActivePalaceLaws = JsonSerializer.Serialize(
                snapshot.ActivePalaceLaws.Select(law => new SnapshotLawDto(
                    law.LawId.Value.ToString(),
                    law.Key, law.Name, law.Version,
                    law.Domains.Select(domain => domain.ToString()).ToArray(),
                    law.DisplayName, law.Description, law.Duration, law.AppliedAtUtc,
                    law.ExpiresAtRoomId, law.ConsumedAtUtc, law.Rarity, law.Polarity,
                    law.IsMajeure, law.RoomKey, law.IsCumulExempt)));
            entity.SnapshotRunItemIds = snapshot.RunItemIds is not null
                ? JsonSerializer.Serialize(snapshot.RunItemIds)
                : null;
            entity.SnapshotRunModifierIds = snapshot.RunModifierIds is not null
                ? JsonSerializer.Serialize(snapshot.RunModifierIds)
                : null;
        }

        return entity;
    }

    public static RoomEntity ToEntity(Room room, Guid runId)
    {
        return new RoomEntity
        {
            Id = room.Id.Value,
            RunId = runId,
            Depth = room.Depth,
            RoomType = room.RoomType.ToString(),
            Theme = room.Theme,
            BossId = room.BossProfile?.BossId,
            BossName = room.BossProfile?.Name,
            BossRoomType = room.BossProfile?.RoomType.ToString(),
            BossDangerHint = room.BossProfile?.DangerHint,
            BossEnemyTemplateKey = room.BossProfile?.EnemyTemplateKey,
            State = room.State.ToString(),
            CurrentNodeDepth = room.CurrentNodeDepth,
            MaxNodeDepth = room.MaxNodeDepth,
            CatalogRoomKey = room.CatalogBinding?.Key,
            CatalogDisplayName = room.CatalogBinding?.DisplayName,
            CatalogNarrativeText = room.CatalogBinding?.NarrativeText,
            EnemyPoolKey = room.CatalogBinding?.EnemyPoolKey,
            RewardPoolKey = room.CatalogBinding?.RewardPoolKey,
            LawPoolKey = room.CatalogBinding?.LawPoolKey,
            CursePoolKey = room.CatalogBinding?.CursePoolKey,
            CatalogIsUnique = room.CatalogBinding?.IsUnique ?? false,
            CurrentNodeId = room.CurrentNodeId?.Value,
            HallSconcesExtinguished = room.HallSconcesExtinguished,
            EntranceMerchantTraded = room.EntranceMerchantTraded,
            HallExitRestUsed = room.HallExitRestUsed,
            HallTreasureState = (int)room.LegacyTreasureState,
            HallTreasureStatesJson = room.TreasureStates.Count == 0 ? null : JsonSerializer.Serialize(room.TreasureStates),
            Nodes = room.Nodes.Select(node => ToEntity(node, room.Id.Value)).ToList(),
            LocalRuleStates = room.LocalRuleStates.Select(rs => ToEntity(rs, room.Id.Value)).ToList()
        };
    }

    public static LocalRuleStateEntity ToEntity(LocalRuleState state, Guid roomId)
    {
        return new LocalRuleStateEntity
        {
            Id = Guid.NewGuid(),
            RoomId = roomId,
            LocalRuleKey = state.LocalRuleKey,
            CumulativeSeverity = state.CumulativeSeverity,
            HasBeenInformed = state.HasBeenInformed,
            TriggeredThresholdsCsv = string.Join(",", state.TriggeredThresholds)
        };
    }

    public static MapNodeEntity ToEntity(MapNode node, Guid roomId)
    {
        return new MapNodeEntity
        {
            Id = node.Id.Value,
            RoomId = roomId,
            EventType = node.EventType.ToString(),
            Row = node.Row,
            Lane = node.Lane,
            RiskLevel = node.RiskLevel,
            CombatRiskTier = node.CombatRiskTier?.ToString(),
            RewardProfile = node.RewardProfile,
            IsBoss = node.IsBoss,
            State = node.State.ToString(),
            ChosenEventOptionId = node.ChosenEventOptionId,
            ExitDestinationRoomKey = node.ExitDestinationRoomKey,
            ExitDestinationDisplayName = node.ExitDestinationDisplayName,
            ParentNodeLinks = node.ParentNodeIds
                .Select(parentId => new MapNodeParentNodeEntity
                {
                    MapNodeId = node.Id.Value,
                    ParentNodeId = parentId.Value
                })
                .ToList()
        };
    }

    public static RunPlayerSnapshotEntity ToPlayerSnapshotEntity(RunPlayerSnapshot snapshot, Guid runId)
    {
        var entity = new RunPlayerSnapshotEntity
        {
            Id = Guid.NewGuid(),
            RunId = runId,
            PlayerId = snapshot.PlayerId,
            DisplayName = snapshot.DisplayName,
            CreatedAtUtc = snapshot.CreatedAtUtc.UtcDateTime,
            Characters = snapshot.Characters
                .Select((c, index) => ToCharacterSnapshotEntity(c, index))
                .ToList()
        };

        return entity;
    }

    public static RunCharacterSnapshotEntity ToCharacterSnapshotEntity(RunCharacterSnapshot snapshot, int order)
    {
        var entityId = Guid.NewGuid();

        var entity = new RunCharacterSnapshotEntity
        {
            Id = entityId,
            CharacterId = snapshot.CharacterId,
            DefinitionKey = snapshot.DefinitionKey,
            DisplayName = snapshot.DisplayName,
            EmotionalRegisterCode = snapshot.EmotionalRegisterCode,
            CurrentVitality = snapshot.CurrentVitality,
            CurrentMana = snapshot.CurrentMana,
            SnapshotOrder = order,
            EquippedItemKeysCsv = string.Join(';', snapshot.EquippedItemKeys),
            EquipmentLoadoutJson = JsonSerializer.Serialize(
                new CharacterLoadoutState(snapshot.EquipmentLoadout, snapshot.EquipmentBaseline, snapshot.TalentKeys, snapshot.EquipmentEvasion)),
            StatBlock = snapshot.StatBlock is not null
                ? ToStatSnapshotEntity(snapshot.StatBlock, entityId)
                : null,
            Skills = snapshot.Skills.Select(s => ToSkillSnapshotEntity(s, entityId)).ToList()
        };

        return entity;
    }

    public static RunCharacterStatSnapshotEntity ToStatSnapshotEntity(RunCharacterStatSnapshot stat, Guid characterSnapshotId)
    {
        return new RunCharacterStatSnapshotEntity
        {
            Id = Guid.NewGuid(),
            CharacterSnapshotId = characterSnapshotId,
            MaxVitality = stat.MaxVitality,
            AttackPower = stat.AttackPower,
            Defense = stat.Defense,
            StartingGuard = stat.StartingGuard,
            Speed = stat.Speed,
            Initiative = stat.Initiative,
            Focus = stat.Focus,
            Mana = stat.Mana,
            Charge = stat.Charge,
            MagicAttack = stat.MagicAttack,
            MagicDefense = stat.MagicDefense,
            Movement = stat.Movement
        };
    }

    public static RunCharacterSkillSnapshotEntity ToSkillSnapshotEntity(RunCharacterSkillSnapshot skill, Guid characterSnapshotId)
    {
        return new RunCharacterSkillSnapshotEntity
        {
            Id = Guid.NewGuid(),
            CharacterSnapshotId = characterSnapshotId,
            SkillDefinitionKey = skill.SkillDefinitionKey,
            DisplayName = skill.DisplayName,
            SkillType = skill.SkillType,
            TargetingMode = skill.TargetingMode,
            EffectType = skill.EffectType,
            ManaCost = skill.ManaCost,
            ChargeCost = skill.ChargeCost,
            BasePower = skill.BasePower,
            Category = skill.Category,
            BasePowerIsPercentOfMaxVitality = skill.BasePowerIsPercentOfMaxVitality,
            TacticalRange = skill.TacticalRange,
            TacticalAreaShape = skill.TacticalAreaShape,
            RequiresLineOfSight = skill.RequiresLineOfSight,
            Cooldown = skill.Cooldown,
            IsUltimate = skill.IsUltimate,
            EmotionalRegister = skill.EmotionalRegister,
            TemporarySlot = skill.TemporarySlot
        };
    }

    // -----------------------------------------------------------------------
    // Entity → Domain
    // -----------------------------------------------------------------------

    public static Run ToDomain(RunEntity entity)
    {
        var rooms = entity.Rooms.Select(ToDomain).ToList();
        var memoryFragments = entity.MemoryFragments
            .OrderBy(f => f.Order)
            .Select(f => f.FragmentKey)
            .ToList();
        var journalEntries = entity.JournalEntries
            .OrderBy(e => e.Order)
            .Select(e => new RunJournalEntry(e.RoomIndex, e.RoomDisplayName, e.Text))
            .ToList();
        var activePalaceLaws = entity.ActivePalaceLaws
            .Select(ToDomain)
            .ToList();

        Run.RunSnapshotData? snapshot = null;
        if (entity.SnapshotCurrentHp.HasValue)
        {
            var snapshotMemoryFragments = string.IsNullOrEmpty(entity.SnapshotMemoryFragments)
                ? []
                : JsonSerializer.Deserialize<string[]>(entity.SnapshotMemoryFragments) ?? [];

            var snapshotLaws = string.IsNullOrEmpty(entity.SnapshotActivePalaceLaws)
                ? []
                : DeserializeSnapshotLaws(entity.SnapshotActivePalaceLaws);

            var snapshotRunItemIds = string.IsNullOrEmpty(entity.SnapshotRunItemIds)
                ? null
                : JsonSerializer.Deserialize<Guid[]>(entity.SnapshotRunItemIds);

            var snapshotRunModifierIds = string.IsNullOrEmpty(entity.SnapshotRunModifierIds)
                ? null
                : JsonSerializer.Deserialize<Guid[]>(entity.SnapshotRunModifierIds);

            snapshot = new Run.RunSnapshotData(
                entity.SnapshotCurrentHp.Value,
                entity.SnapshotAttack ?? 0,
                entity.SnapshotDefense ?? 0,
                entity.SnapshotSpeed ?? 0,
                snapshotMemoryFragments,
                snapshotLaws,
                snapshotRunItemIds,
                snapshotRunModifierIds);
        }

        var emotionalAffinityMatrix = DeserializeEmotionalAffinityMatrix(entity);
        var mode = Enum.TryParse<RunMode>(entity.Mode, out var runMode) ? runMode : RunMode.Normal;
        var activeTacticalCombat = entity.ActiveCombat is not null
            ? TacticalCombatPersistenceMapper.ToDomain(entity.ActiveCombat, emotionalAffinityMatrix, ignoreRiskTier: true)
            : null;

        var playerState = entity.PlayerState is not null
            ? PlayerRuntimeStatePersistenceMapper.ToDomain(entity.PlayerState)
            : null;

        var runItems = entity.InventoryItems.Select(item => ToDomainRunItem(item)).ToList();

        var runModifiers = entity.RunModifiers
            .Where(modifier => modifier.Type is not ("PalaceCombatMemory" or "ReputationChangeDoubled" or "WoundHealingBlocked"))
            .Select(m => RunModifier.Rehydrate(
                new RunModifierId(m.Id),
                Enum.Parse<RunModifierType>(m.Type),
                m.Value,
                Enum.Parse<RunModifierDuration>(m.Duration),
                m.SourceType,
                m.SourceKey,
                m.CreatedAtUtc,
                m.ConsumedAtUtc,
                m.ValueMode ?? "Flat",
                m.StackPolicy ?? "Additive",
                m.ExpiresAtRoomId,
                m.ExpiresAtCombatId)).ToList();

        var playerSnapshot = entity.PlayerSnapshot is not null
            ? ToDomainPlayerSnapshot(entity.PlayerSnapshot)
            : null;

        var lifecycle = NormalizeLifecycle(entity.Status, entity.Outcome);

       var run = Run.Rehydrate(
            new RunId(entity.Id),
            entity.PlayerId,
            entity.Seed,
            entity.GeneratorVersion,
            entity.MarkovMatrixVersion,
            lifecycle.Status,
            new RoomId(entity.CurrentRoomId),
            entity.ActiveCombatId.HasValue ? new CombatId(entity.ActiveCombatId.Value) : null,
            entity.PendingRewardOfferId.HasValue ? new RewardOfferId(entity.PendingRewardOfferId.Value) : null,
            entity.MaxHp,
            entity.CurrentHp,
            entity.Attack,
            entity.Defense,
            entity.Speed,
            entity.Focus,
            new DateTimeOffset(entity.StartedAtUtc, TimeSpan.Zero),
            entity.EndedAtUtc.HasValue ? new DateTimeOffset(entity.EndedAtUtc.Value, TimeSpan.Zero) : null,
            entity.SavedAtUtc.HasValue ? new DateTimeOffset(entity.SavedAtUtc.Value, TimeSpan.Zero) : null,
            entity.CurrentRoomIndex,
            rooms,
            memoryFragments,
            activePalaceLaws,
            entity.PreSuspendStatus is not null ? Enum.Parse<RunStatus>(entity.PreSuspendStatus) : null,
            snapshot,
            playerState,
            runItems,
            runModifiers,
            playerSnapshot: playerSnapshot,
            activeCurse: entity.ActiveCurses.FirstOrDefault() is { } curseEntity ? ToDomain(curseEntity) : null,
            runItemCapacity: entity.RunItemCapacity > 0 ? entity.RunItemCapacity : Run.DefaultRunItemCapacity,
            typedDamageReductions: string.IsNullOrWhiteSpace(entity.TypedDamageReductionsJson)
                ? null
                : JsonSerializer.Deserialize<Dictionary<string, int>>(entity.TypedDamageReductionsJson),
            hitChanceBonusPercent: entity.HitChanceBonusPercent,
            dotDurationReductionPercent: entity.DotDurationReductionPercent,
            dotDamageReductionPercent: entity.DotDamageReductionPercent,
            magicDamageBonusPercent: entity.MagicDamageBonusPercent,
            magicDamageReductionPercent: entity.MagicDamageReductionPercent,
            criticalChanceBonusPercent: entity.CriticalChanceBonusPercent,
            guardBonusPercent: entity.GuardBonusPercent,
            dotDamageBonusPercent: entity.DotDamageBonusPercent,
            journalEnabled: entity.JournalEnabled,
            journalEntries: journalEntries,
            lawDenialEnabled: entity.LawDenialEnabled,
            lawDenialLastUsedRoomIndex: entity.LawDenialLastUsedRoomIndex,
            lastPromulgationFloorIndex: entity.LastPromulgationFloorIndex,
            activeTacticalCombat: activeTacticalCombat,
            emotionalAffinityMatrix: emotionalAffinityMatrix,
            suspendedSevereLawModifierIds: string.IsNullOrWhiteSpace(entity.SuspendedSevereLawModifierIdsJson)
                ? null
                : JsonSerializer.Deserialize<Guid[]>(entity.SuspendedSevereLawModifierIdsJson),
            outcome: lifecycle.Outcome,
            revision: entity.Revision,
            technicalRecoveryState: Enum.TryParse<TechnicalRecoveryState>(entity.TechnicalRecoveryState, out var recoveryState)
                ? recoveryState
                : TechnicalRecoveryState.None,
            himLitProtectionEnabled: entity.HimLitProtectionEnabled,
            healingBonusPercent: entity.HealingBonusPercent,
            caliceInfiniEnabled: entity.CaliceInfiniEnabled,
            caliceInfiniLastUsedRoomIndex: entity.CaliceInfiniLastUsedRoomIndex,
            magicAttack: entity.MagicAttack,
            magicDefense: entity.MagicDefense,
            mode: mode,
            explorationMode: (ExplorationMode)entity.ExplorationMode);

        RehydrateNpcEncounters(run, entity);
        run.RestoreProgressionMode(
            Enum.TryParse<RunProgressionMode>(entity.ProgressionMode, out var progressionMode)
                ? progressionMode
                : RunProgressionMode.Standard,
            Enum.TryParse<StoryDifficulty>(entity.StoryDifficulty, out var storyDifficulty)
                ? storyDifficulty
                : null,
            entity.DifficultyLevel,
            entity.ProgressionMode == RunProgressionMode.Story.ToString()
                ? new StoryRunOverlay(
                    entity.StorySequenceKey,
                    entity.StorySequenceVersion,
                    entity.StoryStepKey,
                    entity.StoryCheckpointKey)
                : null);
        RehydrateKnowledgeEntries(run, entity);
        RehydrateAmbientConversationStates(run, entity);
        return run;
    }

    private static EmotionalAffinityMatrixSnapshot DeserializeEmotionalAffinityMatrix(RunEntity entity)
    {
        if (string.IsNullOrWhiteSpace(entity.EmotionalAffinityMatrixVersion))
            throw new InvalidOperationException($"Run '{entity.Id}' has no emotional affinity matrix version.");
        if (string.IsNullOrWhiteSpace(entity.EmotionalAffinityMatrixJson))
            throw new InvalidOperationException($"Run '{entity.Id}' has no emotional affinity matrix snapshot.");

        var rules = JsonSerializer.Deserialize<EmotionalAffinityRuleSnapshot[]>(entity.EmotionalAffinityMatrixJson)
            ?? throw new InvalidOperationException($"Run '{entity.Id}' has an invalid emotional affinity matrix snapshot.");
        return EmotionalAffinityMatrixSnapshot.Create(entity.EmotionalAffinityMatrixVersion, rules);
    }

    public static Room ToDomain(RoomEntity entity)
    {
        var nodes = entity.Nodes.Select(ToDomain).ToList();
        var localRuleStates = entity.LocalRuleStates.Select(ToDomain).ToList();

        var bossProfile = string.IsNullOrWhiteSpace(entity.BossId)
            ? null
            : RoomBossProfile.Create(
                entity.BossId,
                entity.BossName ?? throw new InvalidOperationException("Boss name is missing."),
                Enum.Parse<RoomType>(entity.BossRoomType ?? throw new InvalidOperationException("Boss room type is missing.")),
                entity.BossDangerHint ?? throw new InvalidOperationException("Boss danger hint is missing."),
                entity.BossEnemyTemplateKey ?? throw new InvalidOperationException("Boss enemy template key is missing."));

        var room = Room.Rehydrate(
            new RoomId(entity.Id),
            entity.Depth,
            Enum.Parse<RoomType>(entity.RoomType),
            entity.Theme,
            bossProfile,
            Enum.Parse<RoomState>(entity.State),
            entity.CurrentNodeDepth,
            nodes,
            entity.CurrentNodeId is { } currentNodeId ? new NodeId(currentNodeId) : null,
            localRuleStates,
            entity.HallSconcesExtinguished, entity.EntranceMerchantTraded, entity.HallExitRestUsed,
            (HallTreasureState)entity.HallTreasureState,
            entity.HallTreasureStatesJson is { } treasureStates
                ? JsonSerializer.Deserialize<Dictionary<Guid, HallTreasureState>>(treasureStates) : null);

        if (!string.IsNullOrWhiteSpace(entity.CatalogRoomKey))
        {
            room.AttachCatalogBinding(new CatalogRoomBinding(
                entity.CatalogRoomKey,
                entity.CatalogDisplayName ?? entity.CatalogRoomKey,
                entity.CatalogNarrativeText,
                entity.EnemyPoolKey,
                entity.RewardPoolKey,
                entity.LawPoolKey,
                entity.CursePoolKey,
                entity.CatalogIsUnique));
        }

        return room;
    }

    public static LocalRuleState ToDomain(LocalRuleStateEntity entity)
    {
        var triggeredThresholds = string.IsNullOrEmpty(entity.TriggeredThresholdsCsv)
            ? []
            : entity.TriggeredThresholdsCsv.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();

        return LocalRuleState.Rehydrate(
            entity.LocalRuleKey, entity.CumulativeSeverity, entity.HasBeenInformed, triggeredThresholds);
    }

    public static MapNode ToDomain(MapNodeEntity entity)
    {
        var parentNodeIds = entity.ParentNodeLinks
            .Select(link => new NodeId(link.ParentNodeId))
            .ToList();

        return MapNode.Rehydrate(
            new NodeId(entity.Id),
            Enum.Parse<NodeEventType>(entity.EventType),
            entity.Row,
            entity.Lane,
            entity.RiskLevel,
            entity.RewardProfile,
            parentNodeIds,
            entity.IsBoss,
            Enum.Parse<NodeState>(entity.State),
            entity.ChosenEventOptionId,
            string.IsNullOrEmpty(entity.CombatRiskTier) ? null : Enum.Parse<RiskTier>(entity.CombatRiskTier),
            entity.ExitDestinationRoomKey,
            entity.ExitDestinationDisplayName);
    }

    public static ActivePalaceLaw ToDomain(RunActivePalaceLawEntity entity)
    {
        var domains = entity.Domains
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(d => Enum.Parse<PalaceLawDomain>(d.Trim()))
            .ToArray();

        return ActivePalaceLaw.Rehydrate(
            new PalaceLawId(entity.LawId),
            entity.Key,
            entity.Name,
            entity.Version,
            domains,
            entity.DisplayName,
            entity.Description,
            entity.Duration,
            entity.AppliedAtUtc,
            entity.ExpiresAtRoomId,
            entity.ConsumedAtUtc,
            entity.Rarity,
            entity.Polarity,
            entity.IsMajeure,
            entity.RoomKey,
            entity.IsCumulExempt);
    }

    public static ActiveCurse ToDomain(ActiveCurseEntity entity)
    {
        return ActiveCurse.Rehydrate(
            entity.Id,
            entity.Key,
            entity.DisplayName,
            entity.Description,
            entity.DifficultyDelta,
            entity.AppliedAtUtc,
            entity.CurseDefinitionKey,
            entity.Severity,
            entity.Duration,
            entity.ExpiresAtRoomId,
            entity.ConsumedAtUtc,
            entity.EffectSetKey);
    }

    public static ActiveCurseEntity ToActiveCurseEntity(ActiveCurse curse, Guid runId)
    {
        return new ActiveCurseEntity
        {
            Id = curse.Id,
            RunId = runId,
            Key = curse.Key,
            DisplayName = curse.DisplayName,
            Description = curse.Description,
            DifficultyDelta = curse.DifficultyDelta,
            AppliedAtUtc = curse.AppliedAtUtc,
            CurseDefinitionKey = curse.CurseDefinitionKey,
            Severity = curse.Severity,
            Duration = curse.Duration,
            ExpiresAtRoomId = curse.ExpiresAtRoomId,
            ConsumedAtUtc = curse.ConsumedAtUtc,
            EffectSetKey = curse.EffectSetKey
        };
    }

    private static ActivePalaceLaw[] DeserializeSnapshotLaws(string json)
    {
        var raw = JsonSerializer.Deserialize<List<SnapshotLawDto>>(json);
        if (raw is null) return [];

        return raw.Select(l => ActivePalaceLaw.Rehydrate(
            new PalaceLawId(Guid.Parse(l.Value)),
            l.Key,
            l.Name,
            l.Version,
            l.Domains.Select(d => Enum.Parse<PalaceLawDomain>(d.Trim())).ToArray(),
            l.DisplayName, l.Description, l.Duration, l.AppliedAtUtc,
            l.ExpiresAtRoomId, l.ConsumedAtUtc, l.Rarity ?? "Commun", l.Polarity ?? "Neutre",
            l.IsMajeure, l.RoomKey, l.IsCumulExempt
        )).ToArray();
    }

    private static RunPlayerSnapshot ToDomainPlayerSnapshot(RunPlayerSnapshotEntity entity)
    {
        var characters = entity.Characters
           .OrderBy(c => c.SnapshotOrder)
           .Select(ToDomainCharacterSnapshot)
           .ToList(); ;

        return RunPlayerSnapshot.Rehydrate(
            entity.Id,
            entity.PlayerId,
            entity.DisplayName,
            new DateTimeOffset(entity.CreatedAtUtc, TimeSpan.Zero),
            characters);
    }

    internal static RunItem ToDomainRunItem(RunItemEntity item) =>
        RunItem.Rehydrate(
            new RunItemId(item.Id),
            item.DefinitionKey,
            item.DisplayName,
            item.Description,
            Enum.Parse<RunItemType>(item.Type),
            Enum.Parse<RunItemRarity>(item.Rarity),
            item.Quantity,
            Enum.Parse<RunItemEffectType>(item.EffectType),
            item.EffectAmount,
            item.CreatedAtUtc,
            definitionVersion: item.DefinitionVersion,
            narrativeText: item.NarrativeText,
            category: item.Category,
            usageMode: item.UsageMode,
            lifecycle: item.Lifecycle,
            maxStack: item.MaxStack,
            effectSummary: item.EffectSummary,
            isUsableInCombat: item.IsUsableInCombat,
            isUsableOutsideCombat: item.IsUsableOutsideCombat,
            sourceRewardOptionId: item.SourceRewardOptionId,
            isContainer: item.IsContainer,
            containerCapacity: item.ContainerCapacity,
            isLiquid: item.IsLiquid,
            containedLiquidDefinitionKey: item.ContainedLiquidDefinitionKey,
            tacticalRange: item.TacticalRange,
            tacticalAreaShape: item.TacticalAreaShape,
            requiresLineOfSight: item.RequiresLineOfSight,
            groundRoomId: item.GroundRoomId,
            origin: Enum.TryParse<RunItemOriginKind>(item.OriginKind, out var originKind)
                ? new RunItemOrigin(originKind, item.OriginRoomName, item.OriginActorName)
                : null);

    internal static IReadOnlyCollection<RunEquipmentAssignment>? ReadPalaceWardrobeAssignments(string? json)
    {
        var loadout = ReadCharacterLoadoutState(json);
        return loadout.Baseline is not null ? loadout.Assignments : null;
    }

    // The existing per-character loadout JSON stores both gear and the run talent selection.
    private sealed record CharacterLoadoutState(
        IReadOnlyCollection<RunEquipmentAssignment> Assignments, RunEquipmentBaseline? Baseline,
        IReadOnlyCollection<string>? TalentKeys = null, int EquipmentEvasion = 0);

    private static CharacterLoadoutState ReadCharacterLoadoutState(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new([], null);
        return json.TrimStart().StartsWith('[')
            ? new(JsonSerializer.Deserialize<RunEquipmentAssignment[]>(json) ?? [], null)
            : JsonSerializer.Deserialize<CharacterLoadoutState>(json) ?? new([], null);
    }

    private static RunCharacterSnapshot ToDomainCharacterSnapshot(RunCharacterSnapshotEntity entity)
    {
        if (entity.StatBlock is null)
        {
            throw new InvalidOperationException(
                $"Character snapshot '{entity.Id}' has no persisted stat block.");
        }

        var statBlock = ToDomainCharacterStatSnapshot(entity.StatBlock);

        var skills = entity.Skills
            .Select(ToDomainCharacterSkillSnapshot)
            .ToList();

        var equipment = ReadCharacterLoadoutState(entity.EquipmentLoadoutJson);
        var snapshot = RunCharacterSnapshot.Rehydrate(
            entity.Id,
            entity.CharacterId,
            entity.DefinitionKey,
            entity.DisplayName,
            statBlock,
            skills,
            string.IsNullOrWhiteSpace(entity.EquippedItemKeysCsv)
                ? []
                : entity.EquippedItemKeysCsv.Split(
                    ';',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            entity.EmotionalRegisterCode,
            entity.CurrentVitality,
            entity.CurrentMana,
            equipment.Assignments);
        if (equipment.Baseline is not null)
            snapshot.SetEquipmentBaseline(equipment.Baseline);
        snapshot.ReplaceTalentKeys(equipment.TalentKeys ?? []);
        snapshot.SetEquipmentEvasion(equipment.EquipmentEvasion);
        return snapshot;
    }

    private static RunCharacterStatSnapshot ToDomainCharacterStatSnapshot(RunCharacterStatSnapshotEntity entity)
    {
        return RunCharacterStatSnapshot.Rehydrate(
            entity.Id,
            entity.MaxVitality,
            entity.AttackPower,
            entity.Defense,
            entity.StartingGuard,
            entity.Speed,
            entity.Initiative,
            entity.Focus,
            entity.Mana,
            entity.Charge,
            entity.MagicAttack,
            entity.MagicDefense,
            entity.Movement);
    }

    private static RunCharacterSkillSnapshot ToDomainCharacterSkillSnapshot(RunCharacterSkillSnapshotEntity entity)
    {
        return RunCharacterSkillSnapshot.Rehydrate(
            entity.Id,
            entity.SkillDefinitionKey,
            entity.DisplayName,
            entity.SkillType,
            entity.TargetingMode,
            entity.EffectType,
            entity.ManaCost,
            entity.ChargeCost,
            entity.BasePower,
            entity.Category,
            entity.BasePowerIsPercentOfMaxVitality,
            entity.TacticalRange,
            entity.TacticalAreaShape,
            entity.RequiresLineOfSight,
            entity.Cooldown,
            entity.IsUltimate,
            entity.EmotionalRegister,
            entity.TemporarySlot);
    }

    // -----------------------------------------------------------------------
    // RewardOffer / RewardOption mapping
    // -----------------------------------------------------------------------

    public static RewardOfferEntity ToRewardOfferEntity(
        Domain.Rewards.RewardOffer offer, Guid runId)
    {
        return new RewardOfferEntity
        {
            Id = offer.Id.Value,
            RunId = runId,
            Source = offer.Source.ToString(),
            State = offer.State.ToString(),
            DefeatedEnemiesJson = SerializeDefeatedEnemies(offer.DefeatedEnemies),
            BonusLootJson = offer.BonusLoot.Count == 0 ? null : JsonSerializer.Serialize(offer.BonusLoot),
            PalaceShardsAwarded = offer.PalaceShardsAwarded,
            CreatedAtUtc = DateTime.UtcNow,
            SelectedAtUtc = null,
            Options = offer.Choices.Select((choice, index) => new RewardOptionEntity
            {
                Id = choice.Id.Value,
                RewardOfferId = offer.Id.Value,
                RewardType = choice.RewardType.ToString(),
                Label = choice.Label,
                Description = choice.Description,
                PayloadKey = choice.PayloadKey,
                SourceEnemyKey = choice.SourceEnemyKey,
                SourceEnemyDisplayName = choice.SourceEnemyDisplayName,
                PalaceShardCost = choice.PalaceShardCost,
                IsSelected = false,
                SelectionOrder = index
            }).ToList()
        };
    }

    public static Domain.Rewards.RewardOffer ToRewardOfferDomain(RewardOfferEntity entity)
    {
        var choices = entity.Options
            .OrderBy(o => o.SelectionOrder)
            .Select(ToRewardChoiceDomain)
            .ToList();

        var source = Enum.Parse<RewardSource>(entity.Source);
        var state = Enum.Parse<RewardOfferState>(entity.State);
        var selectedChoiceId = entity.Options
            .FirstOrDefault(o => o.IsSelected)
            ?.Id is Guid selectedId
            ? new RewardChoiceId(selectedId)
            : (RewardChoiceId?)null;

        return Domain.Rewards.RewardOffer.Rehydrate(
            new RewardOfferId(entity.Id),
            source,
            choices,
            state,
            selectedChoiceId,
            DeserializeDefeatedEnemies(entity.DefeatedEnemiesJson),
            entity.BonusLootJson is { } json ? JsonSerializer.Deserialize<BonusLootEntry[]>(json) : null,
            entity.PalaceShardsAwarded);
    }

    private sealed record DefeatedEnemyLootEntrySnapshot(
        string ItemKey,
        string ItemDisplayName,
        string Rarity,
        int DropPercent);

    private sealed record DefeatedEnemySummarySnapshot(
        string EnemyKey,
        string DisplayName,
        string Description,
        int Count,
        List<DefeatedEnemyLootEntrySnapshot> LootEntries);

    private static string? SerializeDefeatedEnemies(IReadOnlyCollection<Domain.Rewards.DefeatedEnemySummary> defeatedEnemies)
    {
        if (defeatedEnemies.Count == 0)
        {
            return null;
        }

        var snapshots = defeatedEnemies.Select(e => new DefeatedEnemySummarySnapshot(
            e.EnemyKey,
            e.DisplayName,
            e.Description,
            e.Count,
            e.LootEntries.Select(l => new DefeatedEnemyLootEntrySnapshot(l.ItemKey, l.ItemDisplayName, l.Rarity, l.DropPercent)).ToList())).ToList();

        return JsonSerializer.Serialize(snapshots);
    }

    private static List<Domain.Rewards.DefeatedEnemySummary> DeserializeDefeatedEnemies(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        var snapshots = JsonSerializer.Deserialize<List<DefeatedEnemySummarySnapshot>>(json) ?? [];

        return snapshots.Select(s => new Domain.Rewards.DefeatedEnemySummary(
            s.EnemyKey,
            s.DisplayName,
            s.Description,
            s.Count,
            s.LootEntries.Select(l => new Domain.Rewards.DefeatedEnemyLootEntry(l.ItemKey, l.ItemDisplayName, l.Rarity, l.DropPercent)).ToList())).ToList();
    }

    public static RewardChoice ToRewardChoiceDomain(RewardOptionEntity entity)
    {
        return RewardChoice.Rehydrate(
            new RewardChoiceId(entity.Id),
            Enum.Parse<RewardType>(entity.RewardType),
            entity.Label,
            entity.Description,
            entity.PayloadKey ?? string.Empty,
            entity.SourceEnemyKey,
            entity.SourceEnemyDisplayName,
            entity.PalaceShardCost);
    }
    private static readonly JsonSerializerOptions NpcJsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private sealed record NpcMemoryEntrySnapshot(string KnowledgeKey, MemoryScope Scope, MemoryProvenance Provenance);

    private sealed record NpcRelationshipSnapshot(
        string NpcKey,
        List<string> Flags,
        int TimesMet,
        string? CurrentDialogueNodeKey,
        Dictionary<RelationshipAxis, int> AxisScores,
        List<NpcMemoryEntrySnapshot> Memories);

    private static string SerializeNpcRelationships(IReadOnlyCollection<NpcRelationship> relationships)
    {
        var snapshots = relationships.Select(r => new NpcRelationshipSnapshot(
            r.NpcKey,
            r.Flags.ToList(),
            r.TimesMet,
            r.CurrentDialogueNodeKey,
            r.AxisScores.ToDictionary(kv => kv.Key, kv => kv.Value),
            r.Memories.Select(m => new NpcMemoryEntrySnapshot(m.KnowledgeKey, m.Scope, m.Provenance)).ToList())).ToList();

        return JsonSerializer.Serialize(snapshots, NpcJsonOptions);
    }

    private static void RehydrateNpcEncounters(Run run, RunEntity entity)
    {
        if (!string.IsNullOrWhiteSpace(entity.NpcRelationshipsJson))
        {
            var snapshots = JsonSerializer.Deserialize<List<NpcRelationshipSnapshot>>(
                entity.NpcRelationshipsJson, NpcJsonOptions) ?? [];

            foreach (var snapshot in snapshots)
            {
                run.RehydrateNpcRelationship(NpcRelationship.Rehydrate(
                    snapshot.NpcKey,
                    snapshot.Flags,
                    snapshot.TimesMet,
                    snapshot.CurrentDialogueNodeKey,
                    snapshot.AxisScores ?? [],
                    (snapshot.Memories ?? []).Select(m => NpcMemoryEntry.Create(m.KnowledgeKey, m.Scope, m.Provenance))));
            }
        }

        run.RehydrateActiveNpcKey(entity.ActiveNpcKey);
    }

    private sealed record KnowledgeVersionSnapshot(string Value, MemoryProvenance Provenance);

    private sealed record KnowledgeEntrySnapshot(string Key, KnowledgeCategory Category, List<KnowledgeVersionSnapshot> Versions);

    private static string SerializeKnowledgeEntries(IReadOnlyCollection<KnowledgeEntry> entries)
    {
        var snapshots = entries.Select(e => new KnowledgeEntrySnapshot(
            e.Key,
            e.Category,
            e.Versions.Select(v => new KnowledgeVersionSnapshot(v.Value, v.Provenance)).ToList())).ToList();

        return JsonSerializer.Serialize(snapshots, NpcJsonOptions);
    }

    internal static void CopyAnalyzedEnemyKnowledge(Run run, string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return;
        foreach (var fact in JsonSerializer.Deserialize<List<KnowledgeEntrySnapshot>>(json, NpcJsonOptions) ?? [])
        {
            if (fact.Key.StartsWith(Run.AnalyzedEnemyKnowledgePrefix, StringComparison.OrdinalIgnoreCase)
                && fact.Versions.Any(version => version.Provenance == MemoryProvenance.Confirmed))
                run.LearnAnalyzedEnemy(fact.Key[Run.AnalyzedEnemyKnowledgePrefix.Length..]);
        }
    }

    private static void RehydrateKnowledgeEntries(Run run, RunEntity entity)
    {
        if (string.IsNullOrWhiteSpace(entity.KnowledgeEntriesJson))
        {
            return;
        }

        var snapshots = JsonSerializer.Deserialize<List<KnowledgeEntrySnapshot>>(
            entity.KnowledgeEntriesJson, NpcJsonOptions) ?? [];

        foreach (var snapshot in snapshots)
        {
            var versions = snapshot.Versions.Select(v => KnowledgeVersion.Create(v.Value, v.Provenance));
            run.RehydrateKnowledgeEntry(KnowledgeEntry.Rehydrate(snapshot.Key, snapshot.Category, versions));
        }
    }

    private sealed record AmbientConversationStateSnapshot(
        string AmbientConversationKey, int? LastTriggeredStep, int TimesTriggered);

    private static string SerializeAmbientConversationStates(IReadOnlyCollection<AmbientConversationState> states)
    {
        var snapshots = states.Select(s => new AmbientConversationStateSnapshot(
            s.AmbientConversationKey, s.LastTriggeredStep, s.TimesTriggered)).ToList();

        return JsonSerializer.Serialize(snapshots, NpcJsonOptions);
    }

    private static void RehydrateAmbientConversationStates(Run run, RunEntity entity)
    {
        if (string.IsNullOrWhiteSpace(entity.AmbientConversationStatesJson))
        {
            return;
        }

        var snapshots = JsonSerializer.Deserialize<List<AmbientConversationStateSnapshot>>(
            entity.AmbientConversationStatesJson, NpcJsonOptions) ?? [];

        foreach (var snapshot in snapshots)
        {
            run.RehydrateAmbientConversationState(AmbientConversationState.Rehydrate(
                snapshot.AmbientConversationKey, snapshot.LastTriggeredStep, snapshot.TimesTriggered));
        }
    }

    private sealed record SnapshotLawDto(
        string Value,
        string Key,
        string Name,
        string Version,
        string[] Domains,
        string? DisplayName = null,
        string? Description = null,
        string? Duration = null,
        DateTime? AppliedAtUtc = null,
        Guid? ExpiresAtRoomId = null,
        DateTime? ConsumedAtUtc = null,
        string? Rarity = null,
        string? Polarity = null,
        bool IsMajeure = false,
        string? RoomKey = null,
        bool IsCumulExempt = false);

    private static (RunStatus Status, RunOutcome? Outcome) NormalizeLifecycle(
        string persistedStatus,
        string? persistedOutcome)
    {
        if (Enum.TryParse<RunOutcome>(persistedOutcome, ignoreCase: true, out var explicitOutcome))
            return (RunStatus.Resolved, explicitOutcome);

        return persistedStatus switch
        {
            nameof(RunStatus.Completed) => (RunStatus.Resolved, RunOutcome.Success),
            nameof(RunStatus.Failed) => (RunStatus.Resolved, RunOutcome.Defeat),
            nameof(RunStatus.Abandoned) => (RunStatus.Resolved, RunOutcome.Abandon),
            nameof(RunStatus.Created) or nameof(RunStatus.RoomResolved) or
                nameof(RunStatus.BossReached) or nameof(RunStatus.Interlude)
                => (RunStatus.Active, null),
            _ when Enum.TryParse<RunStatus>(persistedStatus, ignoreCase: true, out var status)
                => (status, null),
            _ => throw new InvalidOperationException(
                $"Persisted run status '{persistedStatus}' is not supported.")
        };
    }

}
