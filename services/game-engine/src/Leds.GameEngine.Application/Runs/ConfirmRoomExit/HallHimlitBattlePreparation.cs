using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;
using Battle = Leds.GameEngine.Domain.Combats.Tactical.TacticalCombat;

namespace Leds.GameEngine.Application.Runs.ConfirmRoomExit;

/// <summary>The same authored Hall duel starts in either exploration mode.</summary>
internal static class HallHimlitBattlePreparation
{
    internal static async Task<(Battle Combat, IReadOnlyList<TacticalCombatEventDto> OpeningEvents)> BuildAsync(
        Run run, NodeId encounter, bool spatial, ICombatFactory combatFactory, ICatalogContentGateway catalog,
        ITacticalCombatFactory tacticalFactory, ITacticalEnemyTurnDriver enemyTurns, IClock clock, CancellationToken ct)
    {
        var room = run.CurrentRoom;
        var id = CombatId.New();
        var draft = CreateDraft(run, encounter);
        var (roster, _) = await RunBattlePreparation.BuildRosterAsync(combatFactory, catalog, id, run, room, draft, ct);
        var now = clock.UtcNow.UtcDateTime;
        var battle = spatial
            ? tacticalFactory.CreateSpatialHallHimlit(id, roster, room, encounter, run, now)
            : tacticalFactory.CreateFromRoster(id, roster, room, encounter, run, now);
        if (spatial)
            run.StartSpatialHallHimlit(battle, encounter);
        else
            run.StartTacticalCombat(battle);

        var ticks = TacticalImpactRecorder.BuildTickEvents(battle);
        var openingTurns = enemyTurns.PlayWhileEnemyHasInitiative(battle);
        TacticalCombatEventDto[] events = [.. ticks, .. openingTurns.Events];
        CombatDamageRecorder.Record(battle, events);
        if (battle.Protagonist is { } protagonist)
            run.SyncProtagonistCombatResources(protagonist);
        return (battle, events);
    }

    private static CombatEncounterDraft CreateDraft(Run run, NodeId node)
    {
        var build = new CampaignEnemyBuild(9999, 0, [],
            new EnemyTalentLoadout(0, 0, false, null, SideBattleRank.Front, []));
        var opponent = new CombatEncounterDraftEnemy(Run.HallExitGuardEnemyKey, "Him’Lit",
            "Him’Lit garde la porte du Hall.", "Boss", BaseDifficulty: 0, MinRiskLevel: 0,
            MaxRiskLevel: 0, Tags: [], SkillKeys: [], Skills: [], EmotionalRegister: "Melancolie",
            AttackPower: 9999, Defense: 9999, Speed: 9999, Focus: 9999, MagicAttack: 9999,
            MagicDefense: 9999, Mana: 9999, Rarity: "Legendary", CampaignBuild: build);

        var room = run.CurrentRoom;
        return new CombatEncounterDraft(run.Id.Value, room.Id.Value, node.Value, room.RoomType.ToString(),
            room.Depth, 0, nameof(NodeEventType.RoomBoss), [opponent], RunBattlePreparation.BuildPartyAllies(run),
            RoomKey: room.CatalogBinding?.Key, CompletedRooms: run.CurrentRoomIndex);
    }
}
