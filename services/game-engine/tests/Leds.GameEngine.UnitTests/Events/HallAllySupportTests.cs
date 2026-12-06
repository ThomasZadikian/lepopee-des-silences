using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Moq;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Events;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Events;

public sealed class HallAllySupportTests
{
    private static readonly CatalogNpcDialogueNode Entry = new("entry", "NPC", [], []);
    private static readonly CatalogNpcDefinition Host = new("npc.majordome", "NPC", "",
        [], [], [], [], DialogueGraph: new CatalogNpcDialogueGraph(
            "test.graph", "1.0", "entry", new Dictionary<string, CatalogNpcDialogueNode> { ["entry"] = Entry }));

    [Fact]
    public void AddChoice_OnlyAtTheEntrancesActualHostDialogue()
    {
        HallAllySupport.Choices(TestGameEngineFactory.CreateRun(), Host, Entry).Should().BeEmpty();
        var run = Hall();
        HallAllySupport.Choices(run, Host with { Key = "npc.other" }, Entry).Should().BeEmpty();
        HallAllySupport.Choices(run, Host, Entry with { Key = "other" }).Should().BeEmpty();
        HallAllySupport.Choices(Hall(RunMode.DeveloperSandbox), Host, Entry).Should().BeEmpty();
        HallAllySupport.Choices(run, Host, Entry).Should().ContainSingle();
    }

    [Fact]
    public void GrantedSupportSurvivesPersistenceButDoesNotCarryToASeparateRun()
    {
        var run = Hall();
        var choice = HallAllySupport.Choices(run, Host, Entry).Single();
        var flag = choice.Consequences.Single(effect => effect.Kind == "SetMemoryFlag").MemoryFlag!;
        run.BeginOrResumeNpcEncounter(Host.Key).SetFlag(flag);
        var reloaded = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));

        HallAllySupport.Granted(reloaded).Should().BeTrue();
        HallAllySupport.Choices(reloaded, Host, Entry).Should().BeEmpty();
        reloaded.ExitMidRoom(DateTimeOffset.UtcNow);
        HallAllySupport.Granted(reloaded).Should().BeTrue();
        HallAllySupport.Granted(Hall()).Should().BeFalse();
    }

    [Fact]
    public async Task GrantChoice_RequiresTheAuthenticatedOwnerBeforeTheResolverRuns()
    {
        var run = Hall();
        var key = HallAllySupport.Choices(run, Host, Entry).Single().Key;
        var repo = new Mock<IRunRepository>();
        repo.Setup(x => x.GetByIdAsync(run.Id, CancellationToken.None)).ReturnsAsync(run);
        var dispatcher = new Mock<ICurrentEventChoiceResolverDispatcher>(MockBehavior.Strict);
        var handler = new ChooseCurrentEventOptionCommandHandler(repo.Object, dispatcher.Object,
            Mock.Of<ICatalogContentGateway>());

        foreach (var claimant in new Guid?[] { null, Guid.NewGuid() })
        {
            await handler.Invoking(x => x.Handle(new(run.Id.Value, key, claimant), CancellationToken.None))
                .Should().ThrowAsync<NotFoundException>();
        }
        HallAllySupport.Granted(run).Should().BeFalse();
    }

    private static Run Hall(RunMode mode = RunMode.Normal)
    {
        var run = TestGameEngineFactory.CreateRun(mode: mode);
        run.CurrentRoom.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null,
            null, null, null, null, true));
        return run;
    }
}
