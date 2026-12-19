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
    [Fact]
    public async Task Internal_start_persists_the_real_tactical_Watcher_and_replays_its_receipt_across_contexts()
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
        using var hiddenMovement = await client.GetAsync($"{root}/session");
        hiddenMovement.StatusCode.Should().Be(HttpStatusCode.NotFound);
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
