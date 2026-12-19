using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Leds.GameEngine.Infrastructure.Persistence.Repositories;

public sealed class EfRunRepository : IRunRepository
{
    private readonly GameEngineDbContext _dbContext;
    private readonly bool _developerTrainingEnabled;

    public EfRunRepository(GameEngineDbContext dbContext, DeveloperCombatTrainingAccess? trainingAccess = null)
    {
        _dbContext = dbContext;
        _developerTrainingEnabled = trainingAccess?.Enabled == true;
    }

    public async Task<Run?> GetByIdAsync(RunId runId, CancellationToken cancellationToken)
    {
        var entity = await _dbContext.Runs
            .AsNoTracking()
            .AsSplitQuery()
            .Include(run => run.Rooms)
                .ThenInclude(room => room.Nodes)
                    .ThenInclude(node => node.ParentNodeLinks)
            .Include(run => run.Rooms)
                .ThenInclude(room => room.LocalRuleStates)
            .Include(run => run.MemoryFragments)
            .Include(run => run.JournalEntries)
            .Include(run => run.ActivePalaceLaws)
            .Include(run => run.ActiveCurses)
            .Include(run => run.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.Skills)
            .Include(run => run.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.BaseStatSnapshot)
            .Include(run => run.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.RuntimeState)
            .Include(run => run.PlayerState)
                .ThenInclude(ps => ps!.Skills)
            .Include(run => run.RunModifiers)
            .Include(run => run.InventoryItems)
            .Include(run => run.PlayerSnapshot)
                .ThenInclude(snapshot => snapshot!.Characters)
                    .ThenInclude(c => c.StatBlock)
            .Include(run => run.PlayerSnapshot)
                .ThenInclude(snapshot => snapshot!.Characters)
                    .ThenInclude(c => c.Skills)
            .FirstOrDefaultAsync(run => run.Id == runId.Value && run.GeneratorVersion == Room.InfiniteWayLayout
                && (run.Mode == nameof(RunMode.Normal) || run.Mode == nameof(RunMode.DeveloperSandbox)
                    || (_developerTrainingEnabled && run.Mode == nameof(RunMode.DeveloperCombatTraining))), cancellationToken);

        return entity is null ? null : RunPersistenceMapper.ToDomain(entity);
    }

    public async Task AddAsync(Run run, CancellationToken cancellationToken)
    {
        // Normal traversals are exclusive per player. Each one inherits the previous
        // normal run's bestiary; no sandbox writes to or backfills the campaign record.
        if (run.Mode == RunMode.Normal)
        {
            var previousKnowledge = await _dbContext.Runs.AsNoTracking()
                .Where(previous => previous.PlayerId == run.PlayerId && previous.Mode == nameof(RunMode.Normal)
                    && previous.GeneratorVersion == Room.InfiniteWayLayout)
                .OrderByDescending(previous => previous.CreatedAtUtc).ThenByDescending(previous => previous.Id)
                .Select(previous => previous.KnowledgeEntriesJson)
                .FirstOrDefaultAsync(cancellationToken);
            RunPersistenceMapper.CopyAnalyzedEnemyKnowledge(run, previousKnowledge);
            await StageLegacyServantRelationshipsAsync(run.PlayerId, cancellationToken);
        }
        var entity = RunPersistenceMapper.ToEntity(run);
        _dbContext.Runs.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task StageLegacyServantRelationshipsAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        // Only completed choices on this exact initiative, never the old "ask" or another
        // player's runs. Do not recover from an open run or fabricate a choice timestamp.
        var facts = await (
            from previous in _dbContext.Runs.AsNoTracking()
            where previous.PlayerId == ownerId && previous.Mode == nameof(RunMode.Normal)
                && previous.GeneratorVersion == Room.InfiniteWayLayout
                && previous.Status != nameof(RunStatus.Active) && previous.Status != nameof(RunStatus.Suspended)
            from room in previous.Rooms
            where room.CatalogRoomKey == Room.HallCatalogKey
            from node in room.Nodes
            where node.EventType == nameof(NodeEventType.Memory) && node.RewardProfile == HallCrackedTray.NodeKey
                && node.State == nameof(NodeState.Resolved)
                && (node.ChosenEventOptionId == "help" || node.ChosenEventOptionId == "report")
                && !_dbContext.OutboxMessages.Any(receipt => receipt.Id == node.Id)
                && !_dbContext.RunMemoryFragments.Any(fragment => fragment.RunId == previous.Id
                    && fragment.FragmentKey == (node.ChosenEventOptionId == "help"
                        ? HallCrackedTrayEffects.Help : HallCrackedTrayEffects.Report))
            select new { NodeId = node.Id, RunId = previous.Id, Choice = node.ChosenEventOptionId!, previous.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        var writer = new EfOutboxWriter(_dbContext);
        foreach (var fact in facts)
            await writer.WriteAsync(new ServantRelationshipFactIntegrationEvent(fact.RunId, ownerId, fact.Choice,
                OccurredAtUtc: null, SourceRunStartedAtUtc: new(DateTime.SpecifyKind(fact.CreatedAtUtc, DateTimeKind.Utc)),
                LegacyNodeId: fact.NodeId), cancellationToken);
    }

    public async Task<Run?> GetOpenByPlayerIdAsync(
        Guid playerId,
        CancellationToken cancellationToken) =>
        await GetOpenByPlayerIdAsync(playerId, RunMode.Normal, cancellationToken);

    public async Task<Run?> GetOpenByPlayerIdAsync(
        Guid playerId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        var runId = await _dbContext.Runs
            .AsNoTracking()
            .Where(entity => entity.PlayerId == playerId &&
                entity.Mode == mode.ToString() &&
                entity.GeneratorVersion == Room.InfiniteWayLayout &&
                (entity.Status == nameof(RunStatus.Active) ||
                 entity.Status == nameof(RunStatus.Suspended)))
            .Select(entity => (Guid?)entity.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return runId.HasValue
            ? await GetByIdAsync(new RunId(runId.Value), cancellationToken)
            : null;
    }

    public Task<bool> HasActiveOrSuspendedAsync(Guid playerId, CancellationToken cancellationToken)
    {
        return HasActiveOrSuspendedAsync(playerId, RunMode.Normal, cancellationToken);
    }

    public Task<bool> HasActiveOrSuspendedAsync(
        Guid playerId,
        RunMode mode,
        CancellationToken cancellationToken)
    {
        return _dbContext.Runs
            .AsNoTracking()
            .AnyAsync(
                entity => entity.PlayerId == playerId &&
                    entity.Mode == mode.ToString() &&
                    entity.GeneratorVersion == Room.InfiniteWayLayout &&
                    (entity.Status == nameof(RunStatus.Active) ||
                     entity.Status == nameof(RunStatus.Suspended)),
                cancellationToken);
    }

    public async Task<PalaceWardrobeSnapshot?> GetLastPalaceWardrobeAsync(
        Guid playerId, CancellationToken cancellationToken)
    {
        // Skip sandbox/training and load only the inventory and the four loadouts, never the room/combat graph.
        var previous = await _dbContext.Runs.AsNoTracking().AsSplitQuery()
            .Where(run => run.PlayerId == playerId && run.Mode == nameof(RunMode.Normal)
                && run.Status == nameof(RunStatus.Resolved) && run.GeneratorVersion == Room.InfiniteWayLayout
                && run.Rooms.Any(room => room.CatalogRoomKey == "room.halldentree"))
            .OrderByDescending(run => run.CreatedAtUtc).ThenByDescending(run => run.Id)
            .Select(run => new
            {
                Members = run.PlayerSnapshot!.Characters.Select(member => new
                {
                    member.DefinitionKey,
                    member.EquipmentLoadoutJson
                }).ToList(),
                Items = run.InventoryItems.Where(item => item.GroundRoomId == null && item.Quantity > 0
                    && (item.Type == nameof(RunItemType.Equipment) || item.Type == nameof(RunItemType.Weapon)
                        || (item.Type == nameof(RunItemType.Relic) && item.UsageMode == "Equip")
                        || item.DefinitionKey == RunItem.PalaceForgeShardKey
                        || item.DefinitionKey == RunItem.PalaceChromaticShardKey)).ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (previous is null) return null;

        var members = previous.Members.Select(member => new
        {
            member.DefinitionKey,
            Assignments = RunPersistenceMapper.ReadPalaceWardrobeAssignments(member.EquipmentLoadoutJson)
        }).ToArray();
        if (members.Length != Run.MaxPartySize || members.Any(member => member.Assignments is null))
            return null;

        var items = previous.Items.Where(item =>
                item.DefinitionKey is not (RunItem.PalaceForgeShardKey or RunItem.PalaceChromaticShardKey))
            .ToDictionary(item => item.Id, item => RunPersistenceMapper.ToDomainRunItem(item));
        PalaceForgeReserve ToReserve(RunItemEntity material) =>
            new(material.Quantity, RunPersistenceMapper.ToDomainRunItem(material).Origin);
        var reserve = previous.Items.SingleOrDefault(item => item.DefinitionKey == RunItem.PalaceForgeShardKey);
        var chromatic = previous.Items
            .Where(item => item.DefinitionKey == RunItem.PalaceChromaticShardKey)
            .Select(ToReserve).ToArray();
        return new PalaceWardrobeSnapshot(items.Values.ToArray(), members.Select(member =>
            new PalaceWardrobeMember(member.DefinitionKey, member.Assignments!
                .Where(slot => slot.SourceOwnedItemInstanceId is null && items.ContainsKey(slot.RunItemId))
                .ToArray())).ToArray(),
            reserve is null ? null : ToReserve(reserve), chromatic);
    }

    public Task UpdateAsync(Run run, CancellationToken cancellationToken) =>
        SaveAsync(run, null, cancellationToken);

    public Task UpdateWithRewardAsync(Run run, RewardOffer offer, CancellationToken cancellationToken) =>
        SaveAsync(run, offer, cancellationToken);

    private async Task SaveAsync(Run run, RewardOffer? offer, CancellationToken cancellationToken)
    {
        var runId = run.Id.Value;
        var combat = _dbContext.SpatialCombatWriteScope;
        var narrative = _dbContext.SpatialNarrativeWriteScope;
        if (narrative is not null && (combat is not null || offer is not null ||
            !(run.CurrentRoom.IsEntranceHall || run.CurrentRoom.IsPalier)))
            throw new InvalidOperationException("The narrative boundary cannot open rewards or write outside Hall and Palier.");
        var spatial = combat ?? narrative;
        var departure = _dbContext.SpatialHallDepartureScope;
        if (departure is not null && (_dbContext.Database.CurrentTransaction is null || spatial is not null
            || departure.Source.RunId != runId || departure.Source.OwnerId != run.PlayerId || offer is not null
            || departure.DestinationRoomId != run.CurrentRoomId.Value || !run.CurrentRoom.IsPalier
            || departure.DestinationRoomId == departure.Source.RoomId))
            throw new InvalidOperationException("The run write does not match the authorized Hall departure transaction.");
        if (spatial is not null && (_dbContext.Database.CurrentTransaction is null
            || spatial.RunId != runId || spatial.OwnerId != run.PlayerId || spatial.RoomId != run.CurrentRoomId.Value))
            throw new InvalidOperationException("The run write does not match the authorized spatial transaction.");

        var parentAlreadyLocked = spatial is not null || departure is not null;
        await using var transaction = !parentAlreadyLocked
            ? await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
            : null;

        // Always lock the parent before touching the aggregate graph. The spatial boundary
        // already owns that lock; other writers (e.g. abandon) must use the same order.
        if (!parentAlreadyLocked)
            await _dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM runs WHERE id = {runId} FOR UPDATE", cancellationToken);

        // Delete existing entity graph first to avoid EF tracking conflicts.
        var existing = await _dbContext.Runs
            .AsSplitQuery()
            .Include(r => r.Rooms)
                .ThenInclude(room => room.Nodes)
                    .ThenInclude(node => node.ParentNodeLinks)
            .Include(r => r.Rooms)
                .ThenInclude(room => room.LocalRuleStates)
            .Include(r => r.MemoryFragments)
            .Include(r => r.JournalEntries)
            .Include(r => r.ActivePalaceLaws)
            .Include(r => r.ActiveCurses)
            .Include(r => r.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.Skills)
            .Include(r => r.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.BaseStatSnapshot)
            .Include(r => r.ActiveCombat)
                .ThenInclude(combat => combat!.Combatants)
                    .ThenInclude(combatant => combatant.RuntimeState)
            .Include(r => r.PlayerState)
                .ThenInclude(ps => ps!.Skills)
            .Include(r => r.RunModifiers)
            .Include(r => r.InventoryItems)
            .Include(r => r.PlayerSnapshot)
                .ThenInclude(snapshot => snapshot!.Characters)
                    .ThenInclude(c => c.StatBlock)
            .Include(r => r.PlayerSnapshot)
                .ThenInclude(snapshot => snapshot!.Characters)
                    .ThenInclude(c => c.Skills)
            .FirstOrDefaultAsync(r => r.Id == runId, cancellationToken);

        if (existing is null)
        {
            throw new InvalidOperationException($"Run with id '{runId}' was not found for update.");
        }

        if (departure is not null && existing.CurrentRoomId != departure.Source.RoomId)
            throw new DbUpdateConcurrencyException("The authorized Hall is no longer the current room.");

        if (existing.Revision != run.Revision)
        {
            throw new DbUpdateConcurrencyException(
                $"Run '{runId}' revision mismatch. Expected {run.Revision}, found {existing.Revision}.");
        }

        var nextRevision = checked(run.Revision + 1);

        _dbContext.Runs.Remove(existing);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _dbContext.ChangeTracker.Clear();
        await _dbContext.Combats
            .Where(combat => combat.RunId == runId)
            .ExecuteDeleteAsync(cancellationToken);
        _dbContext.ChangeTracker.Clear();

        // Add fresh entity graph.
        var entity = RunPersistenceMapper.ToEntity(run);
        entity.Revision = nextRevision;
        _dbContext.Runs.Add(entity);
        await _dbContext.SaveChangesAsync(cancellationToken);
        if (offer is not null)
        {
            _dbContext.RewardOffers.Add(RunPersistenceMapper.ToRewardOfferEntity(offer, runId));
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        if (transaction is not null)
            await transaction.CommitAsync(cancellationToken);
        // In the spatial scope the callback may build a response with this revision. It is
        // returned to the caller only if the owning transaction commits; discard it on errors.
        run.AcceptPersistedRevision(nextRevision);
    }

    private void UpdateRooms(RunEntity existing, RunEntity incoming)
    {
        var existingRoomIds = existing.Rooms.Select(r => r.Id).ToHashSet();
        var incomingRoomIds = incoming.Rooms.Select(r => r.Id).ToHashSet();

        var roomsToRemove = existing.Rooms
            .Where(r => !incomingRoomIds.Contains(r.Id))
            .ToList();

        foreach (var room in roomsToRemove)
        {
            existing.Rooms.Remove(room);
        }

        foreach (var incomingRoom in incoming.Rooms)
        {
            var existingRoom = existing.Rooms.FirstOrDefault(r => r.Id == incomingRoom.Id);

            if (existingRoom is null)
            {
                existing.Rooms.Add(incomingRoom);
                continue;
            }

            existingRoom.Depth = incomingRoom.Depth;
            existingRoom.RoomType = incomingRoom.RoomType;
            existingRoom.Theme = incomingRoom.Theme;
            existingRoom.BossId = incomingRoom.BossId;
            existingRoom.BossName = incomingRoom.BossName;
            existingRoom.BossRoomType = incomingRoom.BossRoomType;
            existingRoom.BossDangerHint = incomingRoom.BossDangerHint;
            existingRoom.BossEnemyTemplateKey = incomingRoom.BossEnemyTemplateKey;
            existingRoom.State = incomingRoom.State;
            existingRoom.CurrentNodeDepth = incomingRoom.CurrentNodeDepth;
            existingRoom.MaxNodeDepth = incomingRoom.MaxNodeDepth;
            existingRoom.CurrentNodeId = incomingRoom.CurrentNodeId;
            existingRoom.HallSconcesExtinguished = incomingRoom.HallSconcesExtinguished;
            existingRoom.EntranceMerchantTraded = incomingRoom.EntranceMerchantTraded;
            existingRoom.HallExitRestUsed = incomingRoom.HallExitRestUsed;
            existingRoom.HallTreasureState = incomingRoom.HallTreasureState;
            existingRoom.HallTreasureStatesJson = incomingRoom.HallTreasureStatesJson;

            UpdateNodes(existingRoom, incomingRoom);
        }
    }

    private void UpdateNodes(RoomEntity existingRoom, RoomEntity incomingRoom)
    {
        var existingNodeIds = existingRoom.Nodes.Select(n => n.Id).ToHashSet();
        var incomingNodeIds = incomingRoom.Nodes.Select(n => n.Id).ToHashSet();

        var nodesToRemove = existingRoom.Nodes
            .Where(n => !incomingNodeIds.Contains(n.Id))
            .ToList();

        foreach (var node in nodesToRemove)
        {
            existingRoom.Nodes.Remove(node);
        }

        foreach (var incomingNode in incomingRoom.Nodes)
        {
            var existingNode = existingRoom.Nodes.FirstOrDefault(n => n.Id == incomingNode.Id);

            if (existingNode is null)
            {
                existingRoom.Nodes.Add(incomingNode);
                continue;
            }

            existingNode.EventType = incomingNode.EventType;
            existingNode.Row = incomingNode.Row;
            existingNode.Lane = incomingNode.Lane;
            existingNode.RiskLevel = incomingNode.RiskLevel;
            existingNode.CombatRiskTier = incomingNode.CombatRiskTier;
            existingNode.RewardProfile = incomingNode.RewardProfile;
            existingNode.IsBoss = incomingNode.IsBoss;
            existingNode.State = incomingNode.State;
            existingNode.ChosenEventOptionId = incomingNode.ChosenEventOptionId;

            UpdateParentNodeLinks(existingNode, incomingNode);
        }
    }

    private void UpdateParentNodeLinks(MapNodeEntity existingNode, MapNodeEntity incomingNode)
    {
        existingNode.ParentNodeLinks.Clear();
        existingNode.ParentNodeLinks.AddRange(incomingNode.ParentNodeLinks);
    }

    private void UpdateMemoryFragments(RunEntity existing, RunEntity incoming)
    {
        existing.MemoryFragments.Clear();
        existing.MemoryFragments.AddRange(incoming.MemoryFragments);
    }

    private void UpdateActivePalaceLaws(RunEntity existing, RunEntity incoming)
    {
        existing.ActivePalaceLaws.Clear();
        existing.ActivePalaceLaws.AddRange(incoming.ActivePalaceLaws);
    }

    private void UpdateRunModifiers(RunEntity existing, RunEntity incoming)
    {
        var existingIds = existing.RunModifiers.Select(m => m.Id).ToHashSet();
        var incomingIds = incoming.RunModifiers.Select(m => m.Id).ToHashSet();

        // Remove modifiers no longer in the domain (shouldn't normally happen).
        var toRemove = existing.RunModifiers.Where(m => !incomingIds.Contains(m.Id)).ToList();
        foreach (var m in toRemove) existing.RunModifiers.Remove(m);

        foreach (var incomingModifier in incoming.RunModifiers)
        {
            var existingModifier = existing.RunModifiers.FirstOrDefault(m => m.Id == incomingModifier.Id);

            if (existingModifier is null)
            {
                existing.RunModifiers.Add(incomingModifier);
                continue;
            }

            // Only mutable field is ConsumedAtUtc.
            existingModifier.ConsumedAtUtc = incomingModifier.ConsumedAtUtc;
        }
    }

    private void UpdateInventoryItems(RunEntity existing, RunEntity incoming)
    {
        var incomingIds = incoming.InventoryItems.Select(i => i.Id).ToHashSet();

        // Remove items no longer present.
        var toRemove = existing.InventoryItems.Where(i => !incomingIds.Contains(i.Id)).ToList();
        foreach (var item in toRemove) existing.InventoryItems.Remove(item);

        foreach (var incomingItem in incoming.InventoryItems)
        {
            var existingItem = existing.InventoryItems.FirstOrDefault(i => i.Id == incomingItem.Id);

            if (existingItem is null)
            {
                // Create a new entity in the context to avoid tracking conflicts.
                var newItem = new RunItemEntity
                {
                    Id = Guid.NewGuid(),
                    RunId = existing.Id,
                    DefinitionKey = incomingItem.DefinitionKey,
                    DefinitionVersion = incomingItem.DefinitionVersion,
                    DisplayName = incomingItem.DisplayName,
                    Description = incomingItem.Description,
                    NarrativeText = incomingItem.NarrativeText,
                    Type = incomingItem.Type,
                    Rarity = incomingItem.Rarity,
                    Category = incomingItem.Category,
                    Quantity = incomingItem.Quantity,
                    MaxStack = incomingItem.MaxStack,
                    UsageMode = incomingItem.UsageMode,
                    Lifecycle = incomingItem.Lifecycle,
                    EffectType = incomingItem.EffectType,
                    EffectAmount = incomingItem.EffectAmount,
                    EffectSummary = incomingItem.EffectSummary,
                    IsUsableInCombat = incomingItem.IsUsableInCombat,
                    IsUsableOutsideCombat = incomingItem.IsUsableOutsideCombat,
                    SourceRewardOptionId = incomingItem.SourceRewardOptionId,
                    OriginKind = incomingItem.OriginKind,
                    OriginRoomName = incomingItem.OriginRoomName,
                    OriginActorName = incomingItem.OriginActorName,
                    IsContainer = incomingItem.IsContainer,
                    ContainerCapacity = incomingItem.ContainerCapacity,
                    IsLiquid = incomingItem.IsLiquid,
                    ContainedLiquidDefinitionKey = incomingItem.ContainedLiquidDefinitionKey,
                    TacticalRange = incomingItem.TacticalRange,
                    TacticalAreaShape = incomingItem.TacticalAreaShape,
                    RequiresLineOfSight = incomingItem.RequiresLineOfSight,
                    GroundRoomId = incomingItem.GroundRoomId,
                    CreatedAtUtc = incomingItem.CreatedAtUtc
                };
                existing.InventoryItems.Add(newItem);
                continue;
            }

            existingItem.Quantity = incomingItem.Quantity;
            existingItem.OriginKind = incomingItem.OriginKind;
            existingItem.OriginRoomName = incomingItem.OriginRoomName;
            existingItem.OriginActorName = incomingItem.OriginActorName;
            existingItem.ContainedLiquidDefinitionKey = incomingItem.ContainedLiquidDefinitionKey;
            existingItem.GroundRoomId = incomingItem.GroundRoomId;
        }
    }

    private void UpdateActiveCombat(RunEntity existingRun, CombatEntity? incomingCombat)
    {
        var existingCombat = existingRun.ActiveCombat;

        if (incomingCombat is null)
        {
            if (existingCombat is not null)
            {
                foreach (var combatant in existingCombat.Combatants)
                {
                    _dbContext.CombatantSkills.RemoveRange(combatant.Skills);
                }
                _dbContext.Combatants.RemoveRange(existingCombat.Combatants);
                _dbContext.Combats.Remove(existingCombat);
                existingRun.ActiveCombat = null;
                existingRun.ActiveCombatId = null;
            }

            return;
        }

        if (existingCombat is null)
        {
            existingRun.ActiveCombat = incomingCombat;
            existingRun.ActiveCombatId = incomingCombat.Id;
            return;
        }

        existingCombat.Status = incomingCombat.Status;
        existingCombat.TurnNumber = incomingCombat.TurnNumber;
        existingCombat.ActiveCombatantId = incomingCombat.ActiveCombatantId;
        existingCombat.UpdatedAtUtc = incomingCombat.UpdatedAtUtc;

        UpdateCombatants(existingCombat, incomingCombat);
    }

    private void UpdateCombatants(CombatEntity existingCombat, CombatEntity incomingCombat)
    {
        var existingCombatantIds = existingCombat.Combatants.Select(c => c.Id).ToHashSet();
        var incomingCombatantIds = incomingCombat.Combatants.Select(c => c.Id).ToHashSet();

        var combatantsToRemove = existingCombat.Combatants
            .Where(c => !incomingCombatantIds.Contains(c.Id))
            .ToList();

        foreach (var combatant in combatantsToRemove)
        {
            _dbContext.CombatantSkills.RemoveRange(combatant.Skills);
            existingCombat.Combatants.Remove(combatant);
        }

        foreach (var incomingCombatant in incomingCombat.Combatants)
        {
            var existingCombatant = existingCombat.Combatants.FirstOrDefault(c => c.Id == incomingCombatant.Id);

            if (existingCombatant is null)
            {
                existingCombat.Combatants.Add(incomingCombatant);
                continue;
            }

            existingCombatant.SourceKey = incomingCombatant.SourceKey;
            existingCombatant.DisplayName = incomingCombatant.DisplayName;
            existingCombatant.Side = incomingCombatant.Side;
            existingCombatant.Archetype = incomingCombatant.Archetype;
            existingCombatant.Rarity = incomingCombatant.Rarity;
            existingCombatant.MaxVitality = incomingCombatant.MaxVitality;
            existingCombatant.CurrentVitality = incomingCombatant.CurrentVitality;
            existingCombatant.Guard = incomingCombatant.Guard;
            existingCombatant.Mana = incomingCombatant.Mana;
            existingCombatant.MaxMana = incomingCombatant.MaxMana;
            existingCombatant.Charge = incomingCombatant.Charge;
            existingCombatant.Status = incomingCombatant.Status;

            UpdateCombatantSkills(existingCombatant, incomingCombatant);
        }
    }

    private void UpdateCombatantSkills(CombatantEntity existingCombatant, CombatantEntity incomingCombatant)
    {
        existingCombatant.Skills.Clear();
        existingCombatant.Skills.AddRange(incomingCombatant.Skills);
    }

    private void UpdatePlayerState(RunEntity existingRun, RunEntity incoming)
    {
        if (incoming.PlayerState is null)
        {
            if (existingRun.PlayerState is not null)
            {
                _dbContext.PlayerRuntimeSkills.RemoveRange(existingRun.PlayerState.Skills);
                _dbContext.PlayerRuntimeStates.Remove(existingRun.PlayerState);
                existingRun.PlayerState = null;
            }

            return;
        }

        if (existingRun.PlayerState is null)
        {
            existingRun.PlayerState = incoming.PlayerState;
            return;
        }

        existingRun.PlayerState.MaxVitality = incoming.PlayerState.MaxVitality;
        existingRun.PlayerState.CurrentVitality = incoming.PlayerState.CurrentVitality;
        existingRun.PlayerState.Guard = incoming.PlayerState.Guard;
        existingRun.PlayerState.Mana = incoming.PlayerState.Mana;
        existingRun.PlayerState.MaxMana = incoming.PlayerState.MaxMana;
        existingRun.PlayerState.Charge = incoming.PlayerState.Charge;

        existingRun.PlayerState.Skills.Clear();
        existingRun.PlayerState.Skills.AddRange(incoming.PlayerState.Skills);
    }
}
