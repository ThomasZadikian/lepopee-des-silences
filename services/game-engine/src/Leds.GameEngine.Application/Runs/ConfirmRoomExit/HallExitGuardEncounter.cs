using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Runs;
using Leds.SharedBuildingBlocks.Time;

namespace Leds.GameEngine.Application.Runs.ConfirmRoomExit;

/// <summary>A starter encounter only, independent of the legacy endgame Him’Lit.</summary>
public sealed class HallExitGuardEncounter(
    IRunRepository runs, ICombatFactory combatFactory, ICatalogContentGateway catalog,
    ITacticalCombatFactory tacticalFactory, ITacticalEnemyTurnDriver enemyTurns,
    ICombatResolutionService outcomes, IClock clock)
{
    public async Task<ConfirmRoomExitResponse> OpenAsync(Run run, NodeId node, CancellationToken ct)
    {
        if (run.ActiveTacticalCombat is { } existing
            && existing.RoomId == run.CurrentRoomId && existing.NodeId == node)
        {
            // HTTP replay after a lost response: do not recreate actors or replay enemy turns.
            return new(RunDto.FromDomain(run), Project(run, existing));
        }

        run.SelectHallExitGuard(node);
        var room = run.CurrentRoom;
        var combatId = CombatId.New();
        var draft = CreateDraft(run, node);
        var (roster, _) = await RunBattlePreparation.BuildRosterAsync(
            combatFactory, catalog, combatId, run, room, draft, ct);
        var combat = tacticalFactory.CreateFromRoster(combatId, roster, room, node, run, clock.UtcNow.UtcDateTime);
        run.StartTacticalCombat(combat);

        var openingTicks = TacticalImpactRecorder.BuildTickEvents(combat);
        var openingTurns = enemyTurns.PlayWhileEnemyHasInitiative(combat);
        TacticalCombatEventDto[] events = [.. openingTicks, .. openingTurns.Events];
        CombatDamageRecorder.Record(combat, events);
        if (combat.Protagonist is { } protagonist)
            run.SyncProtagonistCombatResources(protagonist);
        var reward = combat.Status is CombatStatus.Completed or CombatStatus.Failed
            ? await outcomes.ApplyOutcomeAsync(run, combat, clock.UtcNow, ct) : null;

        if (reward is null) await runs.UpdateAsync(run, ct);
        else await runs.UpdateWithRewardAsync(run, reward, ct);

        return new(RunDto.FromDomain(run), Project(run, combat), events, HallExitGuardStarted: true);
    }

    private static TacticalCombatRuntimeDto Project(Run run, Domain.Combats.Tactical.TacticalCombat combat) =>
        TacticalCombatRuntimeDto.FromDomain(combat, CombatItemHelper.GetUsableBattleItems(run, combat), run);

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
