using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.IntegrationEvents;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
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
    private readonly IPlayerProfileGateway _playerProfileGateway;
    private readonly IOutboxWriter _outboxWriter;
    private readonly ILogger<CombatResolutionService> _logger;
    private readonly ICatalogContentGateway? _catalog;

    public CombatResolutionService(
        RewardOfferFactory rewardOfferFactory,
        GroundLootBuilder groundLootBuilder,
        IPlayerProfileGateway playerProfileGateway,
        IOutboxWriter outboxWriter,
        ILogger<CombatResolutionService> logger, ICatalogContentGateway? catalog = null)
    {
        _rewardOfferFactory = rewardOfferFactory;
        _groundLootBuilder = groundLootBuilder;
        _playerProfileGateway = playerProfileGateway;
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
        if (combat.Status is CombatStatus.Completed or CombatStatus.Failed)
        {
            run.CapturePartyResources(combat.Allies);
        }

        if (DeveloperCombatTraining.IsTraining(run))
        {
            // Training has a real combat lifecycle but never touches campaign loot, currencies or Player events.
            if (combat.Status == CombatStatus.Completed)
            {
                run.CompleteActiveCombat();
                run.CompleteRun(now);
            }
            else if (combat.Status == CombatStatus.Failed)
                run.FailActiveCombat(now);
            return null;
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
                if (run.Mode == RunMode.Normal && combat.Enemies.Any(TacticalCombat.IsHallButler))
                    rewardOffer.RecordBonusLoot(await GrantHallButlerLootAsync(run, cancellationToken));
                if (run.Mode != RunMode.DeveloperSandbox)
                {
                    await AwardCombatEclatsAsync(run, rewardOffer, cancellationToken);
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

    private async Task<IReadOnlyCollection<BonusLootEntry>> GrantHallButlerLootAsync(Run run, CancellationToken ct)
    {
        if (_catalog is null) throw new InvalidOperationException("Catalog is required for Hall rewards.");
        var shards = await _catalog.GetItemDefinitionByKeyAsync(RunItem.PalaceForgeShardKey, ct);
        var tea = await _catalog.GetItemDefinitionByKeyAsync(TacticalCombat.ButlerTeaItem, ct);
        if (!shards.IsSuccess || !tea.IsSuccess)
            throw new InvalidOperationException("The Majordome’s authored rewards are missing from Catalog.");
        var origin = new RunItemOrigin(RunItemOriginKind.Combat, run.CurrentRoom.CatalogBinding?.DisplayName,
            "Le Majordome");
        // Grant each crystal independently, so a partially full stack can still collect one.
        RunItem[] items =
        [
            CatalogRunItemMapper.Create(shards.Value, 1), CatalogRunItemMapper.Create(shards.Value, 1),
            CatalogRunItemMapper.Create(tea.Value, 1)
        ];
        // The first drop may become the bag stack and grow when later drops merge
        // into it. Capture the individual quantities before applying the grants.
        var grants = items.Select(item => (item.Id, item.DefinitionKey, item.DisplayName, item.Rarity, item.Quantity)).ToArray();
        run.DropCombatLootOnGround(items, origin);

        // A drop merged into an existing stack has no separate instance in the bag.
        // Only IDs still present on the ground represent pieces not collected at victory.
        var leftOnGround = run.GroundItems.Select(item => item.Id).ToHashSet();
        return grants.GroupBy(item => new { item.DefinitionKey, item.DisplayName, item.Rarity })
            .Select(group => new BonusLootEntry(
                group.Key.DefinitionKey, group.Key.DisplayName, group.Key.Rarity.ToString(),
                group.Where(item => !leftOnGround.Contains(item.Id)).Sum(item => item.Quantity),
                group.Where(item => leftOnGround.Contains(item.Id)).Sum(item => item.Quantity),
                origin.ActorName)).ToArray();
    }

    private async Task<RewardOffer> CreateRewardOfferAsync(Run run, ICombatContext combat, MapNode? combatNode, CancellationToken cancellationToken)
    {
        var eventType = combatNode?.EventType ?? NodeEventType.Combat;
        if (run.Mode == RunMode.Normal)
            eventType = CampaignCombatEvent.Normalize(eventType);
        var source = eventType switch
        {
            NodeEventType.Rare => RewardSource.Rare,
            NodeEventType.Elite => RewardSource.Elite,
            NodeEventType.RoomBoss => RewardSource.RoomBoss,
            NodeEventType.FinalBoss => RewardSource.RoomBoss,
            _ => RewardSource.Combat
        };

        return await _rewardOfferFactory.CreateCombatRewardOfferAsync(
            source,
            eventType,
            run.Mode == RunMode.Normal ? (int)RiskTier.Unrated : (int)(combatNode?.CombatRiskTier ?? RiskTier.Tendu),
            combat.Enemies,
            run.Seed,
            run.Id.Value,
            combat.Id.Value,
            cancellationToken,
            run.RunModifiers,
            authoredOnly: run.Mode == RunMode.Normal);
    }

    // Must never block or fail combat resolution: the reward offer always ships
    // even if the Player Service is unreachable.
    private async Task AwardCombatEclatsAsync(Run run, RewardOffer rewardOffer, CancellationToken cancellationToken)
    {
        var amount = rewardOffer.CombatScaling?.EclatsBaseAmount ?? 0;
        if (amount <= 0)
        {
            return;
        }

        try
        {
            await _playerProfileGateway.AwardCurrencyAsync(run.PlayerId, amount, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to award combat Éclats for player {PlayerId}", run.PlayerId);
        }
    }

    /// <summary>
    /// Modèle Hadès (ambiance) : un petit butin secondaire tombe visiblement au sol à
    /// nœud du combat en plus de l'offre de récompense à choix, jamais à sa place (voir
    /// GroundLootBuilder, qui tire d'un pool distinct). Sans nœud de combat, le butin
    /// secondaire est omis et la récompense principale reste inchangée. Ne doit jamais bloquer ni
    /// faire échouer la résolution du combat : même posture non-bloquante que
    /// AwardCombatEclatsAsync.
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
