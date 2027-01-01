using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using Battle = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.Spatial;

public sealed record SpatialHallPreparedBattle(Battle Combat, IReadOnlyList<TacticalCombatEventDto> OpeningEvents);

public interface ISpatialHallWatcherCombatPreparation
{
    Task<SpatialHallPreparedBattle> PrepareAsync(Run run, NodeId siteId, CatalogEnemyDefinition? resident, CancellationToken ct);
}

/// <summary>Builds and attaches the authored Watcher fight under the caller’s scoped transaction.
/// The caller handles terminal settlement, request receipts and persistence.</summary>
public sealed class SpatialHallWatcherCombatPreparation(
    ICombatEncounterDraftGenerator drafts,
    ICombatFactory combatFactory,
    ITacticalCombatFactory tacticalFactory,
    ITacticalEnemyTurnDriver enemyTurns,
    ICatalogContentGateway catalog,
    IClock clock) : ISpatialHallWatcherCombatPreparation
{
    public async Task<SpatialHallPreparedBattle> PrepareAsync(
        Run run, NodeId siteId, CatalogEnemyDefinition? resident, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(run);


        var room = run.CurrentRoom;
        var patrol = SpatialPatrol.IsPatrol(siteId);
        if (run.ExplorationMode != ExplorationMode.Spatial || run.Mode != RunMode.Normal
            || run.Status != RunStatus.Active || !(room.IsEntranceHall || patrol && room.IsPalier) || siteId.Value == Guid.Empty
            || run.HasActiveCombat || run.HasPendingRewardOffer || (!patrol && resident?.Key != Battle.WatcherKey))
            throw new DomainException("Le Veilleur ne peut pas être engagé ici.");

        var party = RunBattlePreparation.BuildPartyAllies(run);
        var heroLevel = run.PlayerSnapshot?.Characters.Take(Run.MaxPartySize)
            .Select(character => 1 + HeroTalentTrees.CurrentSelection(character.DefinitionKey,character.TalentKeys).Count)
            .DefaultIfEmpty(1).Max() ?? 1;
        var draft = await drafts.GenerateAsync(new(
            RunId: run.Id.Value, RoomId: room.Id.Value, NodeId: siteId.Value,
            RoomType: room.RoomType.ToString(), RoomIndex: room.Depth,
            RiskLevel: (int)RiskTier.Unrated, EncounterType: nameof(NodeEventType.Combat), EnemyCount: patrol ? 1 + siteId.Value.ToByteArray()[0] % 2 : 1,
            ActivePalaceLaws: run.ActivePalaceLaws,
            RoomClimate: RoomWeather.Resolve(room.Id.Value, run.RunModifiers)?.ToString(), PartyAllies: party,
            RoomKey: room.CatalogBinding?.Key, InfiniteWayEncounterSeed: run.Seed,
            HeroLevel: heroLevel, CompletedRooms: run.CurrentRoomIndex, AuthoredHallWatcher: patrol ? null : resident), ct);

        if (!patrol && (draft.Enemies.Count != 1 || draft.Enemies.Single() is not { EnemyKey: Battle.WatcherKey, CampaignBuild: not null }))
            throw new InvalidOperationException("The spatial Hall expects exactly one published Watcher.");

        var modifiers = run.GetActiveModifiers(RunModifierType.NextCombatDifficultyMultiplier)
            .Concat(run.GetActiveModifiers(RunModifierType.CombatDifficultyMultiplier))
            .Concat(run.GetActiveModifiers(RunModifierType.PermanentCombatDifficultyBonus))
            .ToArray();
        if (modifiers.Length > 0)
            draft = draft with { DifficultyMultiplier = draft.DifficultyMultiplier * (1.0 + modifiers.Sum(m => m.Value)) };

        var id = CombatId.New();
        var (roster, _) = await RunBattlePreparation.BuildRosterAsync(combatFactory, catalog, id, run, room, draft, ct);
        var battle = tacticalFactory.CreateSpatialOrdinary(id, roster, room, siteId, run, clock.UtcNow.UtcDateTime);
        run.StartSpatialHallCombat(battle, siteId);

        var ticks = TacticalImpactRecorder.BuildTickEvents(battle);
        var opening = enemyTurns.PlayWhileEnemyHasInitiative(battle);
        TacticalCombatEventDto[] events = [.. ticks, .. opening.Events];
        CombatDamageRecorder.Record(battle, events);
        if (battle.Protagonist is { } protagonist)
            run.SyncProtagonistCombatResources(protagonist);
        return new(battle, events);
    }
}
