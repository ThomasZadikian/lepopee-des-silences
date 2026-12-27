using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Rewards.Loot;
using Leds.GameEngine.Application.Rewards.RewardOfferFactory;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Domain.Runs;
using Microsoft.Extensions.Logging;

namespace Leds.GameEngine.Application.Combats.Resolution;

public interface ICombatResolutionService
{
    /// <summary>Applique l'issue du combat à la run : victoire, défaite et récompenses.</summary>
    Task<RewardOffer?> ApplyOutcomeAsync(Run run, ICombatContext combat, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public sealed class CombatResolutionService : ICombatResolutionService
{
    private readonly RewardOfferFactory _rewardOfferFactory;
    private readonly GroundLootBuilder _groundLootBuilder;
    private readonly IOutboxWriter _outboxWriter;
    private readonly ILogger<CombatResolutionService> _logger;
    private readonly ICatalogContentGateway? _catalog;

    public CombatResolutionService(
        RewardOfferFactory rewardOfferFactory,
        GroundLootBuilder groundLootBuilder,
        IOutboxWriter outboxWriter,
        ILogger<CombatResolutionService> logger, ICatalogContentGateway? catalog = null)
    {
        _rewardOfferFactory = rewardOfferFactory;
        _groundLootBuilder = groundLootBuilder;
        _outboxWriter = outboxWriter;
        _logger = logger;
        _catalog = catalog;
    }

    public async Task<RewardOffer?> ApplyOutcomeAsync(
        Run run,
        ICombatContext combat,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (DeveloperCombatTraining.IsTraining(run))
            return await TrainingCombatResolution.Instance.ApplyOutcomeAsync(run, combat, now, cancellationToken);

        if (combat.Status == CombatStatus.Completed && run.ActiveCombatId != combat.Id)
            return null; // Already settled, or not this run's active fight.

        if (combat.Status is CombatStatus.Completed or CombatStatus.Failed or CombatStatus.ScriptedDefeat)
        {
            run.CapturePartyResources(combat.Allies);
        }

        switch (combat.Status)
        {
            case CombatStatus.Completed:
                // Doit être lu AVANT de compléter (l'état du nœud peut changer).
                var combatNode = run.CurrentRoom.CurrentSelectedNode;

                run.CompleteActiveCombat();
                run.ConsumeNextCombatModifiers();
                run.AppendJournalEntry(RunJournalNarrator.DescribeCombatVictory(
                    combat.Enemies.Select(e => e.DisplayName).ToArray()));

                var rewardOffer = await CreateRewardOfferAsync(run, combat, combatNode, cancellationToken);
                run.SetPendingRewardOffer(rewardOffer.Id);
                if (run.ExplorationMode == ExplorationMode.Spatial)
                    run.BindSpatialHallReward((combat as TacticalCombat
                        ?? throw new InvalidOperationException("The spatial engagement must be tactical.")).NodeId, combat.Id, rewardOffer.Id);
                if (run.Mode == RunMode.Normal)
                {
                    var bonusLoot = await GrantGuaranteedLootAsync(run, combat.Enemies, cancellationToken);
                    if (bonusLoot.Count > 0) rewardOffer.RecordBonusLoot(bonusLoot);
                    var amount = CombatPalaceShardPayout.Calculate(run.Seed, run.Id.Value, combat.Enemies);
                    if (amount > 0)
                    {
                        rewardOffer.RecordPalaceShardAward(amount);
                        // Staged on the same EF context and committed with the run's revision.
                        // A failed/concurrent victory cannot publish an independent credit.
                        await _outboxWriter.WriteAsync(new CombatVictoryPalaceShardsIntegrationEvent(
                            combat.Id.Value, run.Id.Value, run.PlayerId, amount), cancellationToken);
                    }
                }
                // Campaign loot comes from encounter definitions, not the old generic ground pool.
                if (run.Mode != RunMode.Normal)
                    await DropCombatLootOnGroundAsync(run, combat, combatNode, cancellationToken);
                return rewardOffer;

            case CombatStatus.Failed:
                run.FailActiveCombat(now);
                run.AppendJournalEntry(RunJournalNarrator.DescribeCombatDefeat(
                    combat.Enemies.Select(e => e.DisplayName).ToArray()));

                var failEvt = RunIntegrationEventFactory.CreateFailed(run, "CombatDefeat", now.UtcDateTime);
                await _outboxWriter.WriteAsync(failEvt, cancellationToken);

                return null;

            default:
                return null;
        }
    }

    private async Task<IReadOnlyCollection<BonusLootEntry>> GrantGuaranteedLootAsync(
        Run run, IReadOnlyCollection<Combatant> enemies, CancellationToken ct)
    {
        var defeated = enemies.Where(enemy => enemy.IsDefeated).DistinctBy(enemy => enemy.Id).ToArray();
        var hasButler = defeated.Any(TacticalCombat.IsHallButler);
        var chromatic = defeated.Where(enemy => string.Equals(enemy.Rarity,
            Combatant.ChromaticRarity, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (!hasButler && chromatic.Length == 0) return [];
        if (_catalog is null) throw new InvalidOperationException("Catalog is required for guaranteed encounter rewards.");

        var grants = new List<(RunItem Item, RunItemOrigin Origin)>();
        var roomName = run.CurrentRoom.CatalogBinding?.DisplayName;
        if (hasButler)
        {
            if (run.MemoryFragments.Any(f => f.StartsWith("palace.v2.", StringComparison.Ordinal))
                && !run.MemoryFragments.Contains("palace.butler"))
                run.AddMemoryFragment("palace.butler");
            var shards = await _catalog.GetItemDefinitionByKeyAsync(RunItem.PalaceForgeShardKey, ct);
            var tea = await _catalog.GetItemDefinitionByKeyAsync(TacticalCombat.ButlerTeaItem, ct);
            if (!shards.IsSuccess || !tea.IsSuccess)
                throw new InvalidOperationException("The Majordome’s authored rewards are missing from Catalog.");
            var origin = new RunItemOrigin(RunItemOriginKind.Combat, roomName, "Le Majordome");
            // Individual grants let a partly full stack collect one piece.
            grants.Add((CatalogRunItemMapper.Create(shards.Value, 1), origin));
            grants.Add((CatalogRunItemMapper.Create(shards.Value, 1), origin));
            grants.Add((CatalogRunItemMapper.Create(tea.Value, 1), origin));
        }
        if (chromatic.Length > 0)
        {
            var shard = await _catalog.GetItemDefinitionByKeyAsync(RunItem.PalaceChromaticShardKey, ct);
            if (!shard.IsSuccess)
                throw new InvalidOperationException("The guaranteed chromatic shard is missing from Catalog.");
            foreach (var enemy in chromatic)
                grants.Add((CatalogRunItemMapper.Create(shard.Value, 1),
                    new RunItemOrigin(RunItemOriginKind.Combat, roomName, enemy.DisplayName)));
        }

        // A drop can become the inventory stack and grow when subsequent drops
        // merge. Capture each grant's original quantity before placing it.
        var awarded = grants.Select(grant => (grant.Item.Id, grant.Item.DefinitionKey,
            grant.Item.DisplayName, grant.Item.Rarity, grant.Item.Quantity, grant.Origin.ActorName)).ToArray();
        foreach (var (item, origin) in grants)
            run.DropCombatLootOnGround([item], origin);

        // A drop merged into an existing stack has no separate instance in the bag.
        // Only IDs still present on the ground were not collected at victory.
        var leftOnGround = run.GroundItems.Select(item => item.Id).ToHashSet();
        return awarded.GroupBy(item => new { item.DefinitionKey, item.DisplayName, item.Rarity, item.ActorName })
            .Select(group => new BonusLootEntry(
                group.Key.DefinitionKey, group.Key.DisplayName, group.Key.Rarity.ToString(),
                group.Where(item => !leftOnGround.Contains(item.Id)).Sum(item => item.Quantity),
                group.Where(item => leftOnGround.Contains(item.Id)).Sum(item => item.Quantity),
                group.Key.ActorName)).ToArray();
    }

    private async Task<RewardOffer> CreateRewardOfferAsync(Run run, ICombatContext combat, MapNode? combatNode, CancellationToken cancellationToken)
    {
        // The threshold encounter is a room boss fought on a physical Exit; the Exit
        // itself is not a reward profile and must never be passed to risk scaling.
        var eventType = combatNode?.EventType == NodeEventType.Exit && run.HasHallExitGuard
            ? NodeEventType.RoomBoss
            : CampaignCombatEvent.Normalize(combatNode?.EventType ?? NodeEventType.Combat);
        var source = eventType switch
        {
            NodeEventType.RoomBoss => RewardSource.RoomBoss,
            NodeEventType.FinalBoss => RewardSource.RoomBoss,
            _ => RewardSource.Combat
        };

        return await _rewardOfferFactory.CreateCombatRewardOfferAsync(
            source,
            eventType,
            (int)RiskTier.Unrated,
            combat.Enemies,
            run.Seed,
            run.Id.Value,
            combat.Id.Value,
            cancellationToken,
            run.RunModifiers,
            authoredOnly: run.Mode == RunMode.Normal);
    }

    /// <summary>
    /// Modèle Hadès (ambiance) : un petit butin secondaire tombe visiblement au sol à
    /// nœud du combat en plus de l'offre de récompense à choix, jamais à sa place (voir
    /// GroundLootBuilder, qui tire d'un pool distinct). Sans nœud de combat, le butin
    /// secondaire est omis et la récompense principale reste inchangée. Ne doit jamais bloquer ni
    /// faire échouer la résolution du combat.
    /// </summary>
    private async Task DropCombatLootOnGroundAsync(Run run, ICombatContext combat, MapNode? combatNode, CancellationToken cancellationToken)
    {
        if (combatNode is null)
        {
            return;
        }

        try
        {
            var items = await _groundLootBuilder.BuildAsync(run.Seed, run.Id.Value, combat.Id.Value, cancellationToken);
            run.DropCombatLootOnGround(items);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to drop ground loot for player {PlayerId}", run.PlayerId);
        }
    }
}


/// <summary>Same terminal bookkeeping for isolated web and native encounters. No campaign writes.</summary>
public sealed class TrainingCombatResolution : ICombatResolutionService
{
    public static readonly TrainingCombatResolution Instance = new();
    public Task<RewardOffer?> ApplyOutcomeAsync(Run run, ICombatContext combat, DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (!DeveloperCombatTraining.IsTraining(run))
            throw new InvalidOperationException("A campaign requires its reward and progression services.");
        if (combat.Status == CombatStatus.Completed && run.ActiveCombatId != combat.Id)
            return Task.FromResult<RewardOffer?>(null);
        if (combat.Status is CombatStatus.Completed or CombatStatus.Failed or CombatStatus.ScriptedDefeat)
            run.CapturePartyResources(combat.Allies);
        // Training has a real combat lifecycle but never touches campaign loot, currencies or Player events.
        if (combat.Status == CombatStatus.Completed)
        {
            run.CompleteActiveCombat();
            run.CompleteRun(now);
        }
        else if (combat.Status == CombatStatus.Failed)
            run.FailActiveCombat(now);
        return Task.FromResult<RewardOffer?>(null);
    }
}
