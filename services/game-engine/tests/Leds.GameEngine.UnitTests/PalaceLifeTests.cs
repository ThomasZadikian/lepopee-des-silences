using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.NodeEvents;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.GameEngine.Application.Runs.Palace;

namespace Leds.GameEngine.UnitTests;

public sealed class PalaceLifeTests
{
    [Fact]
    public void ReturningToHallPreservesBothRoomConversations()
    {
        var entry = new PalaceDefinition("curieux", "Nom", 10, "Indice", "Hall", "Palier",
            "Fil", "Aider", "Rappel", "Anomalie", "Apparition", ["A", "B"], ["C", "D"]);
        var view = PalaceLife.Compose(entry, 2, "room.halldentree", 2, true, true, true,
            false, ["hallTalk.listen", "landingTalk.listen"]);
        Assert.Equal(new[] { "A  /  B", "C  /  D" }, view.History);
    }

    [Theory]
    [InlineData(true, "conversation dans le Hall")]
    [InlineData(false, "première étape du Hall")]
    public void MourningGuidanceNamesTheActionAvailableInThisMode(bool spatial, string action)
    {
        var room = Room.Create(0, RoomType.Memory, "test", null,
            [MapNode.Create(NodeEventType.Combat, 0, "test", 0, 0, [])]);
        room.AttachCatalogBinding(new(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var mode = spatial ? ExplorationMode.Spatial : ExplorationMode.LegacyNode;
        var run = Run.StartNew(Guid.NewGuid(), "guidance", Room.InfiniteWayLayout, "v1", room,
            DateTimeOffset.UtcNow, explorationMode: mode, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        run.AddMemoryFragment("palace.v2.deuil.1");
        Assert.Contains(action, PalaceLife.Project(run)!.Offers.Single(offer => offer.Id == "start").Hint);
        run.AddMemoryFragment("palace.choice.start.accept");
        Assert.Contains(action, PalaceLife.Project(run)!.NextStep);
        if (!spatial) return;
        run.RecordSpatialPalaceDiscovery(new(SpatialPalaceLandmark.First, Guid.NewGuid(), run.Revision, 0, 1));
        Assert.Contains("Déposer les lys", PalaceLife.Project(run)!.NextStep);
        Assert.DoesNotContain("conversation dans le Hall", PalaceLife.Project(run)!.NextStep);
    }

    private static PalaceView View(string id, string[] facts, bool hall = true, bool free = true, bool thomas = true) =>
        PalaceLife.Compose(new PalaceDefinition(id, "Nom", 10, "Indice", "Hall", "Palier",
            "Fil", "Aider", "Rappel", "Anomalie", "Apparition"),
            2, hall ? "room.halldentree" : "room.palier", 2, free, thomas, true, true, facts);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyTheMatchingAccountMemorySurvivesAsAWitness(bool matches)
    {
        var run = TestGameEngineFactory.CreateRun();
        run.CurrentRoom.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null,
            null, null, null, null, false));
        var theme = PalaceLife.Select(run.Seed).Id;
        var other = theme == "deuil" ? "fete" : "deuil";
        PalaceLife.Initialize(run, [$"memory.{other}.1", $"memory.{theme}.{(matches ? 1 : 2)}"]);
        var saved = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        Assert.Equal(matches, saved.MemoryFragments.Contains("palace.witness"));
        Assert.DoesNotContain(PalaceLife.Project(saved)!.Offers, offer => offer.Id == "witness");
    }

    [Theory]
    [InlineData("ordinaire")]
    [InlineData("deuil")]
    [InlineData("fete")]
    [InlineData("melancolique")]
    [InlineData("hostile")]
    [InlineData("assoupi")]
    [InlineData("curieux")]
    [InlineData("bienveillant")]
    [InlineData("oublie")]
    public void WitnessAppearsOnceAfterTheFirstLandingStep(string theme)
    {
        var entry = new PalaceDefinition(theme, "Nom", 10, "Indice", "Hall", "Palier",
            "Fil", "Aider", "Rappel", "Anomalie", "Apparition");
        PalaceView Project(int step, params string[] facts) => PalaceLife.Compose(entry, 2,
            "room.palier", step, true, true, true, false, facts, witness: true);

        Assert.DoesNotContain(Project(0).Offers, offer => offer.Id == "witness");
        var offer = Assert.Single(Project(1).Offers, item => item.Id == "witness");
        Assert.Contains(offer.Choices, choice => choice.Id == "remember");
        var after = Project(2, "witness.remember");
        Assert.DoesNotContain(after.Offers, item => item.Id == "witness");
        Assert.Contains("Indice", Assert.Single(after.History));
        Assert.DoesNotContain(Project(2, "witness.pass").Offers, item => item.Id == "witness");
    }

    [Fact]
    public void SeedIsStableAndAllStatesReachable()
    {
        var ids = new HashSet<string>();
        for (int i = 0; i < 1000; i++)
        {
            var seed = $"test-{i}";
            var selection = PalaceLife.Select(seed);
            Assert.Equal(selection, PalaceLife.Select(seed));
            Assert.InRange(selection.Intensity, 1, 4);
            ids.Add(selection.Id);
        }
        Assert.Equal(9, ids.Count);
    }

    [Fact]
    public void BouquetCanBeLeftOnAnyRouteAndOnlyReadOnce()
    {
        Assert.Contains(View("deuil", ["start.accept"]).Offers, o => o.Id == "seat");
        string[] facts = ["start.accept", "seat.keep"];
        Assert.Contains(View("deuil", facts, false).Offers, o => o.Id == "late");
        Assert.Contains(View("deuil", [.. facts, "late.leave"], false).Offers, o => o.Id == "end");
        Assert.DoesNotContain(View("deuil", [.. facts, "late.leave", "end.read"], false).Offers, o => o.Id == "end");
    }

    [Fact]
    public void PartyRequiresThomasAndSealedLetterForBall()
    {
        Assert.DoesNotContain(View("fete", [], thomas: false).Offers, o => o.Id == "start");
        Assert.Contains(View("fete", ["start.accept"]).Offers, o => o.Id == "anomaly");
        Assert.DoesNotContain(View("fete", ["start.open"]).Offers, o => o.Id == "anomaly");
        Assert.Null(View("fete", ["music.march"], false).Nuance);
    }

    [Theory]
    [InlineData("ordinaire")]
    [InlineData("melancolique")]
    [InlineData("hostile")]
    [InlineData("assoupi")]
    [InlineData("curieux")]
    [InlineData("bienveillant")]
    [InlineData("oublie")]
    public void FreeExplorationOnlyAndDeclineHasNoConclusion(string theme)
    {
        Assert.Empty(View(theme, [], free: false).Offers);
        Assert.Empty(View(theme, ["start.decline", "anomaly.pass"], false).Offers);
        Assert.Contains(View(theme, ["start.accept"], false).Offers, o => o.Id == "end");
    }

    [Fact]
    public void RibbonPointsToTheLandingAndRemovesTheHintOnceRead()
    {
        Assert.Null(View("bienveillant", []).NextStep);
        Assert.Null(View("bienveillant", ["start.decline"]).NextStep);
        var hall = View("bienveillant", ["start.accept"]);
        Assert.Contains("Palier", hall.NextStep);
        Assert.DoesNotContain(hall.Offers, offer => offer.Id == "end");
        var landing = View("bienveillant", ["start.accept"], false);
        Assert.Contains("Lire le registre", landing.NextStep);
        Assert.Contains(landing.Offers, offer => offer.Id == "end" && offer.Choices.Any(choice => choice.Id == "read"));
        var resolved = View("bienveillant", ["start.accept", "end.read"], false);
        Assert.Null(resolved.NextStep);
        Assert.DoesNotContain(resolved.Offers, offer => offer.Id == "end");
    }

    [Theory]
    [InlineData("ordinaire")]
    [InlineData("deuil")]
    [InlineData("fete")]
    [InlineData("melancolique")]
    [InlineData("hostile")]
    [InlineData("assoupi")]
    [InlineData("curieux")]
    [InlineData("bienveillant")]
    [InlineData("oublie")]
    public void EveryAcceptedThreadShowsTheNextConcreteAction(string theme)
    {
        Assert.Null(View(theme, ["start.decline"]).NextStep);
        Assert.Contains("Palier", View(theme, ["start.accept"]).NextStep);
        var landing = View(theme, ["start.accept"], false);
        Assert.Contains(theme == "deuil" ? "Déposer les lys" : "Lire le registre", landing.NextStep);
        Assert.Null(View(theme, ["start.accept", "end.read"], false).NextStep);
    }

    [Fact]
    public void SpecialBranchesAndVisionsPointToActionsActuallyAvailable()
    {
        Assert.Contains("Déposer les lys", View("deuil", ["start.accept"]).NextStep);
        Assert.Contains("Palier", View("deuil", ["start.accept", "seat.keep"]).NextStep);
        Assert.Contains("Lire le registre", View("deuil", ["start.accept", "late.leave"], false).NextStep);
        Assert.Contains("Lire le registre", View("fete", ["start.open"], false).NextStep);
        var scene = View("deuil", ["start.accept", "anomaly.see"]);
        Assert.Contains("Revenir au Palais", scene.NextStep);
        Assert.Contains("Passer la scène", scene.NextStep);
        Assert.Contains("Déposer les lys", View("deuil", ["start.accept", "anomaly.see", "vision.finish"]).NextStep);
    }

    [Theory]
    [InlineData("start.ask")]
    [InlineData("start.decline")]
    [InlineData("hallTalk.listen")]
    [InlineData("hallTalk.pass")]
    [InlineData("landingTalk.listen")]
    [InlineData("landingTalk.pass")]
    [InlineData("fire.listen")]
    [InlineData("fire.pass")]
    [InlineData("buffet.taste")]
    [InlineData("buffet.pass")]
    [InlineData("music.waltz")]
    [InlineData("music.march")]
    [InlineData("anomaly.pass")]
    [InlineData("vision.finish")]
    [InlineData("vision.skip")]
    [InlineData("end.read")]
    [InlineData("witness.remember")]
    [InlineData("witness.pass")]
    public void StandaloneChoicesAndConclusionsHaveExplicitFeedback(string choice)
    {
        Assert.False(string.IsNullOrWhiteSpace(View("ordinaire", [choice]).LastInteraction));
    }

    [Fact]
    public void EventHintsExplainOfferedChoicesWithoutChangingThem()
    {
        var festival = View("fete", ["start.accept"], thomas: true);
        Assert.All(festival.Offers, offer => Assert.False(string.IsNullOrWhiteSpace(offer.Hint)));
        var end = Assert.Single(View("fete", ["start.open"], false).Offers, offer => offer.Id == "end");
        Assert.Contains("conclure", end.Hint);
        Assert.Equal("read", Assert.Single(end.Choices).Id);
        Assert.Contains("vision", Assert.Single(View("fete", ["start.accept", "anomaly.see"]).Offers).Id);
        Assert.Null(View("fete", []).LastInteraction);
    }

    [Fact]
    public async Task ServerValidatesOwnershipRevisionAndReplayAfterStorage()
    {
        var run = TestGameEngineFactory.CreateRun();
        run.CurrentRoom.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null,
            null, null, null, null, false));
        Assert.Null(PalaceLife.Project(run));
        PalaceLife.Initialize(run);
        var view = PalaceLife.Project(run)!;
        var offer = view.Offers.First();
        var repo = new StubRunRepository();
        await repo.AddAsync(run, CancellationToken.None);
        var handler = new ResolvePalaceHandler(repo, Moq.Mock.Of<Leds.GameEngine.Application.Abstractions.IOutboxWriter>());
        var d = new PalaceDecision(run.CurrentRoom.Id.Value, run.Revision, Guid.NewGuid(), offer.Id, offer.Choices.First().Id);
        var cmd = new ResolvePalace(run.Id.Value, run.PlayerId, d);
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(cmd with { PlayerId = Guid.NewGuid() }, default));
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(cmd with { Decision = d with { ExpectedRevision = -1 } }, default));
        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(cmd with { Decision = d with { ChoiceId = "fake" } }, default));
        await handler.Handle(cmd, default);
        await handler.Handle(cmd, default);
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var after = PalaceLife.Project(restored)!;
        Assert.Single(after.History);
        Assert.Equal(view.Theme, after.Theme);
        Assert.DoesNotContain(after.Offers, o => o.Id == offer.Id);
        Assert.Equal(run.CurrentRoom.AvailableNodes.Count, restored.CurrentRoom.AvailableNodes.Count);
    }

    [Fact]
    public void VisionResumesWithoutLosingOtherOffers()
    {
        var scene = View("deuil", ["start.accept", "anomaly.see"]);
        Assert.Equal("vision", Assert.Single(scene.Offers).Id);
        Assert.Contains("anomaly",scene.Traces);
        var returned = View("deuil", ["start.accept", "anomaly.see", "vision.finish"]);
        Assert.Contains(returned.Offers, o => o.Id == "seat");
        Assert.DoesNotContain(returned.Offers, o => o.Id is "vision" or "anomaly");
    }

    [Fact]
    public void OpeningAtFireCancelsBallAndAffectsRegistry()
    {
        string[] facts = ["start.accept", "fire.open"];
        Assert.DoesNotContain(View("fete",facts).Offers, o => o.Id == "anomaly");
        Assert.Contains(View("fete",facts,false).Offers, o => o.Id == "end" && o.Title.Contains("ouvert"));
        Assert.Contains("lily",View("deuil",["start.accept","seat.leave"],false).Traces);
    }
}
