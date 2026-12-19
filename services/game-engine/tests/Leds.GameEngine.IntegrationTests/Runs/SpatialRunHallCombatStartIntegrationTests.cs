using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Domain.Rewards;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Leds.GameEngine.UnitTests.Common;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallCombatStartIntegrationTests(GameEngineApiFactory factory)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Internal_Watcher_start_and_turns_persist_and_resume_through_flee_or_victory(bool win)
    {
        factory.ResetDatabase();
        using var hall = SpatialRunHallNavigationEndpointTests.HallHost(factory);
        var run = await SpatialRunHallNavigationEndpointTests.Start(hall, GameEngineApiFactory.TestPlayerId);
        using var battleHost = CombatHost(hall, new ArrivalClock());
        var scope = new SpatialRunScope(run.PlayerId, run.Id, run.CurrentRoom.Id);
        using var client = battleHost.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        var root = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        using var opened = await client.PostAsync($"{root}/session", content: null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK, because: await opened.Content.ReadAsStringAsync());
        var session = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;

        var order = new SpatialHallStartOrder(Guid.NewGuid(), run.Revision, 1, session.GeometryRevision);
        using var testScope = battleHost.Services.CreateScope();
        var clock = (ArrivalClock)testScope.ServiceProvider.GetRequiredService<TimeProvider>();
        var app = testScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatStart>();
        var repo = testScope.ServiceProvider.GetRequiredService<IRunRepository>();
        (await app.StartWatcherAsync(scope, order with { ExpectedMovementRevision = 0 }, default))
            .Status.Should().Be(SpatialHallStartStatus.OutOfRange);

        using var walk = await client.PostAsJsonAsync($"{root}/commands", new SpatialPreviewOrder(
            Guid.NewGuid(), session.RoomInstanceId, session.Revision, session.GeometryRevision, new(60, 38), null));
        walk.StatusCode.Should().Be(HttpStatusCode.OK, because: await walk.Content.ReadAsStringAsync());
        (await app.StartWatcherAsync(scope, order, default)).Status.Should().Be(SpatialHallStartStatus.NotArrived);
        clock.Arrive();

        // No outside client can select this path until the scoped combat/loot routes exist.
        using var hiddenStart = await client.PostAsJsonAsync($"{root}/encounters/veilleur-tapis/start", order);
        hiddenStart.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var before = (await repo.GetByIdAsync(new RunId(run.Id), default))!;
        before.ActiveCombatId.Should().BeNull();

        var start = await app.StartWatcherAsync(scope, order, default);
        start.Status.Should().Be(SpatialHallStartStatus.Started);
        var persisted = (await repo.GetByIdAsync(new RunId(run.Id), default))!;
        var actual = persisted.RequireActiveTacticalCombat();
        actual.Id.Value.Should().Be(start.View!.CombatId);
        actual.Enemies.Should().ContainSingle().Which.SourceKey.Should().Be(TacticalCombat.WatcherKey);
        actual.Allies.Should().HaveCount(3);
        persisted.CurrentRoom.CurrentNodeId.Should().BeNull();
        persisted.CurrentRoom.CurrentNodeDepth.Should().Be(run.CurrentRoom.CurrentNodeDepth);
        persisted.Revision.Should().Be(run.Revision + 1);

        using var retryScope = battleHost.Services.CreateScope();
        var otherApp = retryScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatStart>();
        var same = await otherApp.StartWatcherAsync(scope, order, default);
        same.Status.Should().Be(SpatialHallStartStatus.Replayed);
        same.View!.CombatId.Should().Be(start.View.CombatId);
        same.View.RunRevision.Should().Be(persisted.Revision);
        var turns = retryScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatTurns>();
        var loaded = await turns.ReadAsync(scope, actual.Id.Value, default);
        loaded!.Combat!.Id.Should().Be(actual.Id.Value);
        var actor = loaded.Combat.ActiveCombatantId!.Value;
        var skip = new SpatialHallTurnOrder(Guid.NewGuid(), actual.Id.Value, persisted.Revision,
            actor, SpatialHallTurnAction.EndTurn);
        (await turns.PlayAsync(scope with { OwnerId = Guid.NewGuid() }, skip, default))
            .Status.Should().Be(SpatialHallTurnStatus.NotFound);
        (await turns.PlayAsync(scope, skip with { CombatId = Guid.NewGuid() }, default))
            .Status.Should().Be(SpatialHallTurnStatus.NotFound);
        (await turns.PlayAsync(scope, skip with { ActingCombatantId = actual.Enemies.Single().Id.Value }, default))
            .Status.Should().Be(SpatialHallTurnStatus.WrongActor);
        var result = await turns.PlayAsync(scope, skip, default);
        result.Status.Should().Be(SpatialHallTurnStatus.Applied);
        result.View!.RunRevision.Should().Be(persisted.Revision + 1);
        using var replayScope = battleHost.Services.CreateScope();
        var reloaded = replayScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatTurns>();
        var replay = await reloaded.PlayAsync(scope, skip, default);
        replay.Status.Should().Be(SpatialHallTurnStatus.Replayed);
        replay.Events.Should().BeEmpty();
        replay.View!.Combat!.ActiveCombatantId.Should().Be(result.View.Combat!.ActiveCombatantId);
        (await reloaded.PlayAsync(scope, skip with { Action = SpatialHallTurnAction.Flee }, default))
            .Status.Should().Be(SpatialHallTurnStatus.DuplicatePayload);
        (await reloaded.PlayAsync(scope, skip with { RequestId = Guid.NewGuid() }, default))
            .Status.Should().Be(SpatialHallTurnStatus.StaleRun);

        using var hiddenMovement = await client.GetAsync($"{root}/session");
        hiddenMovement.StatusCode.Should().Be(HttpStatusCode.NotFound);

        if (win)
        {
            // A controlled one-hit opponent keeps the test fast while exercising the
            // real targeting, damage, loot-offer and outbox lifecycle.
            var armed = (await repo.GetByIdAsync(new RunId(run.Id), default))!;
            armed.RequireActiveTacticalCombat().Enemies.Single().DebugSetVitals(1, 0);
            await repo.UpdateAsync(armed, default);
        }

        SpatialHallTurnOrder? last = null;
        SpatialHallTurnResult? terminal = null;
        var moved = false;
        for (var elapsed = 0; elapsed < 12; elapsed++)
        {
            var current = (await repo.GetByIdAsync(new RunId(run.Id), default))!;
            var combat = current.RequireActiveTacticalCombat();
            var active = combat.Allies.Single(ally => ally.Id.Value == combat.ActiveCombatantId);
            var command = new SpatialHallTurnOrder(Guid.NewGuid(), combat.Id.Value, current.Revision,
                active.Id.Value, SpatialHallTurnAction.EndTurn);
            if (win && SideBattleTargeting.ResolveTargets(combat, active, TacticalBasicAttack.For(active),
                combat.Enemies.Single().Id.Value).Count > 0)
                command = command with { Action = SpatialHallTurnAction.Skill, SkillKey = TacticalBasicAttack.Key,
                    TargetCombatantId = combat.Enemies.Single().Id.Value };
            else if (!win && moved && combat.CanFlee)
                command = command with { Action = SpatialHallTurnAction.Flee };
            else if (!win && combat.LegalVoluntaryMoveRanks(active).Contains(SideBattleRank.Back))
                command = command with { Action = SpatialHallTurnAction.Move, Rank = "back" };

            var played = await reloaded.PlayAsync(scope, command, default);
            played.Status.Should().Be(SpatialHallTurnStatus.Applied);
            if (command.Action == SpatialHallTurnAction.Move)
            {
                moved = true;
                played.Events.Should().NotBeEmpty();
            }
            if (played.View!.EncounterState == SpatialHallEncounterState.Active) continue;
            last = command;
            terminal = played;
            break;
        }

        terminal.Should().NotBeNull("the Watcher fixture should reach the intended terminal outcome");
        terminal!.View!.EncounterState.Should().Be(win ? SpatialHallEncounterState.Won : SpatialHallEncounterState.Fled);
        if (win)
        {
            last!.Action.Should().Be(SpatialHallTurnAction.Skill);
            terminal.Events.Should().NotBeEmpty();
            var rewards = replayScope.ServiceProvider.GetRequiredService<IRewardOfferRepository>();
            var reward = await rewards.GetByIdAsync(new RewardOfferId(terminal.View.PendingRewardOfferId!.Value), default);
            reward.Should().NotBeNull();
            reward!.IsPending.Should().BeTrue();
        }
        else
        {
            moved.Should().BeTrue();
            terminal.View.PendingRewardOfferId.Should().BeNull();
        }

        using var finishedScope = battleHost.Services.CreateScope();
        var finished = finishedScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatTurns>();
        var fresh = await finished.ReadAsync(scope, actual.Id.Value, default);
        fresh!.EncounterState.Should().Be(terminal.View.EncounterState);
        fresh.Combat.Should().BeNull();
        fresh.PendingRewardOfferId.Should().Be(terminal.View.PendingRewardOfferId);
        var retried = await finished.PlayAsync(scope, last!, default);
        retried.Status.Should().Be(SpatialHallTurnStatus.Replayed);
        retried.Events.Should().BeEmpty();
        retried.View!.RunRevision.Should().Be(terminal.View.RunRevision);
        var db = finishedScope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
        (await db.OutboxMessages.CountAsync(message => message.Id == actual.Id.Value))
            .Should().Be(win ? 1 : 0);

    }

    private static WebApplicationFactory<Program> CombatHost(WebApplicationFactory<Program> hall, ArrivalClock clock) =>
        hall.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            string[] keys =
            [
                TacticalCombat.WatcherAttack, TacticalCombat.WatcherWard, TacticalCombat.WatcherInquisition,
                TacticalCombat.WatcherVigil, TacticalCombat.WatcherSight, TacticalCombat.WatcherLantern
            ];
            services.RemoveAll<ICatalogContentGateway>();
            services.AddSingleton<ICatalogContentGateway>(new StubCatalogContentGateway
            {
                ActiveEnemyDefinitions =
                [
                    new CatalogEnemyDefinition(TacticalCombat.WatcherKey, "Le Veilleur", "Gardien du Hall",
                        "Guard", ["Threshold"], 2, 1, 5, ["hall", "unique-escort"],
                        keys, 2, AttackPower: 12, Defense: 12, Speed: 9, Focus: 4, Mana: 60,
                        MagicAttack: 10, MagicDefense: 16, Registre: "Deni", BoundRoomKeys: [Room.HallCatalogKey])
                ],
                SupplementalSkillDefinitions = keys.Select(key => key == TacticalCombat.WatcherWard
                    ? new CatalogSkillDefinition(key, "Regard protecteur", "Protection", "Buff", "SingleAlly",
                        "WatcherWard", 15, 0, 0, [], EmotionalRegister: "Deni")
                    : new CatalogSkillDefinition(key, "Frappe du Veilleur", "Frappe", "Damage", "SingleEnemy",
                        "Damage", 0, 0, 14, [], EmotionalRegister: "Deni")).ToArray(),
            });
        }));

    private sealed class ArrivalClock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 19, 18, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Arrive() => _now += TimeSpan.FromMinutes(1);
    }
}
