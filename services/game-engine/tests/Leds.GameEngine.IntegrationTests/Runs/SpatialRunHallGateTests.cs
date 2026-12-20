using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Runs.Spatial;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Leds.GameEngine.Domain.Runs.Spatial;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Leds.GameEngine.IntegrationTests.Runs;

[Collection("GameEngineApi")]
public sealed class SpatialRunHallGateTests(GameEngineApiFactory factory)
{
    [Fact]
    public async Task Registers_a_pass_then_plays_and_recovers_the_actual_Himlit_duel_without_a_room_transition()
    {
        factory.ResetDatabase();
        using var hall = SpatialRunHallNavigationEndpointTests.HallHost(factory, fourParty: true);
        var clock = new GateClock();
        using var host = hall.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
            SpatialHallPublicGateEndpointTests.PublishPalier(services);
        }));
        var run = await SpatialRunHallNavigationEndpointTests.Start(host, GameEngineApiFactory.TestPlayerId);
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", "Player");
        using var testScope = host.Services.CreateScope();
        var gate = testScope.ServiceProvider.GetRequiredService<SpatialRunHallGate>();
        var scope = new SpatialRunScope(run.PlayerId, run.Id, run.CurrentRoom.Id);
        var path = $"/api/v2/runs/{run.Id}/rooms/{run.CurrentRoom.Id}/spatial";
        using var opened = await client.PostAsync($"{path}/session", content: null);
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        var begin = (await opened.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        var starter = testScope.ServiceProvider.GetRequiredService<SpatialRunHallHimlitStart>();
        var blockedDuel = new SpatialHallStartOrder(Guid.NewGuid(), run.Revision, begin.Revision, begin.GeometryRevision);
        (await starter.StartAsync(scope, blockedDuel, default)).Status.Should().Be(SpatialHallStartStatus.ClearanceRequired);
        var index = (await gate.ReadAsync(scope, default))!;
        index.Stage.Should().Be(SpatialHallGateStage.Uncommitted);
        index.Registry.ApproachCell.Should().NotBe(index.Post.ApproachCell);
        index.HasClearance.Should().BeFalse();
        (await gate.ReadAsync(scope with { OwnerId = Guid.NewGuid() }, default)).Should().BeNull();

        var sign = new SpatialHallGateOrder(Guid.NewGuid(), index.RunRevision, begin.Revision,
            begin.GeometryRevision, SpatialHallGateAction.Sign);
        (await gate.ActAsync(scope, sign, default)).Status.Should().Be(SpatialHallGateStatus.OutOfRange);
        var atPost = await Walk(begin, index.Post.ApproachCell);
        clock.Arrive();
        var present = sign with { RequestId = Guid.NewGuid(), ExpectedMovementRevision = atPost.Revision,
            Action = SpatialHallGateAction.Present };
        (await gate.ActAsync(scope, present, default)).Status.Should().Be(SpatialHallGateStatus.PassMissing);
        var atRegistry = await Walk(atPost, index.Registry.ApproachCell);
        sign = sign with { ExpectedMovementRevision = atRegistry.Revision };
        (await gate.ActAsync(scope, sign, default)).Status.Should().Be(SpatialHallGateStatus.NotArrived);
        clock.Arrive();
        var signed = await gate.ActAsync(scope, sign, default);
        signed.Status.Should().Be(SpatialHallGateStatus.Applied);
        signed.View!.Stage.Should().Be(SpatialHallGateStage.PassSigned);
        signed.View.HasClearance.Should().BeFalse();
        signed.View.RunRevision.Should().Be(run.Revision + 1);

        using var recoveredScope = host.Services.CreateScope();
        var recovered = recoveredScope.ServiceProvider.GetRequiredService<SpatialRunHallGate>();
        (await recovered.ActAsync(scope, sign, default)).Status.Should().Be(SpatialHallGateStatus.Replayed);
        (await recovered.ActAsync(scope, sign with { Action = SpatialHallGateAction.Present }, default))
            .Status.Should().Be(SpatialHallGateStatus.DuplicatePayload);
        (await recovered.ActAsync(scope, present with { ExpectedRunRevision = signed.View.RunRevision,
            ExpectedMovementRevision = atRegistry.Revision }, default)).Status.Should().Be(SpatialHallGateStatus.OutOfRange);

        var returnedToPost = await Walk(atRegistry, index.Post.ApproachCell);
        clock.Arrive();
        present = present with { ExpectedRunRevision = signed.View.RunRevision, ExpectedMovementRevision = returnedToPost.Revision };
        var accepted = await recovered.ActAsync(scope, present, default);
        accepted.Status.Should().Be(SpatialHallGateStatus.Applied);
        accepted.View!.Stage.Should().Be(SpatialHallGateStage.PassPresented);
        accepted.View.HasClearance.Should().BeTrue();
        (await recovered.ActAsync(scope, present with { RequestId = Guid.NewGuid(), ExpectedRunRevision = accepted.View.RunRevision }, default))
            .Status.Should().Be(SpatialHallGateStatus.AlreadyApplied);
        (await recovered.ActAsync(scope, sign, default)).View!.Stage.Should().Be(SpatialHallGateStage.PassPresented);

        var repo = recoveredScope.ServiceProvider.GetRequiredService<IRunRepository>();
        var saved = (await repo.GetByIdAsync(new RunId(run.Id), default))!;
        saved.CurrentRoomId.Value.Should().Be(run.CurrentRoom.Id);
        saved.CurrentRoom.CurrentNodeId.Should().BeNull();
        saved.HasActiveCombat.Should().BeFalse();
        saved.HasPendingRewardOffer.Should().BeFalse();
        saved.CurrentRoom.HallExitGuardDefeated.Should().BeFalse();
        saved.MustDefeatHallExitGuard.Should().BeTrue();
        saved.RunItems.Should().HaveCount(run.InventoryItems.Count);
        using var stillClosed = await client.PostAsJsonAsync($"{path}/exits/escalier-principal/confirm", present);
        stillClosed.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var duelOrder = blockedDuel with { ExpectedRunRevision = saved.Revision, ExpectedMovementRevision = returnedToPost.Revision };
        (await starter.StartAsync(scope, duelOrder, default)).Status.Should().Be(SpatialHallStartStatus.OutOfRange);
        var atThreshold = await Walk(returnedToPost, new SpatialCell(48, 10));
        duelOrder = duelOrder with { ExpectedMovementRevision = atThreshold.Revision };
        (await starter.StartAsync(scope, duelOrder, default)).Status.Should().Be(SpatialHallStartStatus.NotArrived);
        clock.Arrive();

        var started = await starter.StartAsync(scope, duelOrder, default);
        started.Status.Should().Be(SpatialHallStartStatus.Started);
        var duelId = started.View!.CombatId;
        var turns = recoveredScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatTurns>();
        (await turns.ReadAsync(scope, duelId, default)).Should().BeNull("Him’Lit is not the Watcher");
        var fight = (await turns.ReadHimlitAsync(scope, duelId, default))!;
        fight.Combat!.CanFlee.Should().BeFalse();
        fight.Combat.Allies.Should().HaveCount(4);
        var startingMana = fight.Run.Party!.Members.ToDictionary(member => member.Id, member => member.Mana);
        var actors = new HashSet<Guid>();

        SpatialHallTurnOrder? last = null;
        for (var turn = 0; turn < 4; turn++)
        {
            var actor = fight.Combat!.ActiveCombatantId!.Value;
            actors.Add(actor).Should().BeTrue();
            last = new(Guid.NewGuid(), duelId, fight.RunRevision, actor, SpatialHallTurnAction.EndTurn);
            var played = await turns.PlayHimlitAsync(scope, last, default);
            played.Status.Should().Be(SpatialHallTurnStatus.Applied);
            fight = played.View!;
            if (turn < 3)
                fight.EncounterState.Should().Be(SpatialHallEncounterState.Active);
            else
                played.Events.Should().Contain(evt => evt.Kind == "HimlitRewriteComplete");
        }

        fight.EncounterState.Should().Be(SpatialHallEncounterState.ScriptedDefeat);
        fight.PendingRewardOfferId.Should().BeNull();
        fight.Run.Status.Should().Be("Active");
        fight.Run.CurrentRoom.Id.Should().Be(run.CurrentRoom.Id);
        fight.Run.Party!.Members.Should().OnlyContain(member => member.CurrentVitality == 1
            && member.Mana == startingMana[member.Id]);
        using var rejoinScope = host.Services.CreateScope();
        var rejoin = rejoinScope.ServiceProvider.GetRequiredService<SpatialRunHallCombatTurns>();
        var afterReload = (await rejoin.ReadHimlitAsync(scope, duelId, default))!;
        afterReload.Combat!.Status.Should().Be("ScriptedDefeat");
        afterReload.RunRevision.Should().Be(fight.RunRevision);
        var replay = await rejoin.PlayHimlitAsync(scope, last!, default);
        replay.Status.Should().Be(SpatialHallTurnStatus.Replayed);
        replay.Events.Should().BeEmpty();
        (await starter.StartAsync(scope, duelOrder, default)).View!.EncounterState.Should().Be(SpatialHallEncounterState.ScriptedDefeat);
        (await rejoin.PlayHimlitAsync(scope, last! with { RequestId = Guid.NewGuid(), ExpectedRunRevision = fight.RunRevision }, default))
            .Status.Should().Be(SpatialHallTurnStatus.BattleNotActive);
        var db = rejoinScope.ServiceProvider.GetRequiredService<GameEngineDbContext>();
        (await db.OutboxMessages.CountAsync()).Should().Be(0);
        using var blockedWalk = await client.GetAsync($"{path}/session");
        blockedWalk.StatusCode.Should().Be(HttpStatusCode.NotFound);

        async Task<SpatialPreviewView> Walk(SpatialPreviewView from, SpatialCell dest)
        {
            using var moved = await client.PostAsJsonAsync($"{path}/commands", new SpatialPreviewOrder(
                Guid.NewGuid(), from.RoomInstanceId, from.Revision, from.GeometryRevision, dest, null));
            moved.StatusCode.Should().Be(HttpStatusCode.OK, because: await moved.Content.ReadAsStringAsync());
            return (await moved.Content.ReadFromJsonAsync<SpatialPreviewView>())!;
        }
    }

    private sealed class GateClock : TimeProvider
    {
        private DateTimeOffset _time = new(2026, 12, 19, 18, 30, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _time;
        public void Arrive() => _time += TimeSpan.FromMinutes(1);
    }
}
