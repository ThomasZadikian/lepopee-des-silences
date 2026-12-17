using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Catalog.Ports;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Events.ChooseEventOption;
using Moq;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Events;

public sealed class HallAllySupportTests
{
    [Fact]
    public async Task RetiredChoiceStillRequiresTheAuthenticatedOwnerBeforeTheResolverRuns()
    {
        var run = TestGameEngineFactory.CreateRun();
        const string key = "run-action.request-hall-support";
        var repo = new Mock<IRunRepository>();
        repo.Setup(x => x.GetByIdAsync(run.Id, CancellationToken.None)).ReturnsAsync(run);
        var dispatcher = new Mock<ICurrentEventChoiceResolverDispatcher>(MockBehavior.Strict);
        var handler = new ChooseCurrentEventOptionCommandHandler(repo.Object, dispatcher.Object, Mock.Of<ICatalogContentGateway>());

        foreach (var claimant in new Guid?[] { null, Guid.NewGuid() })
        {
            await handler.Invoking(x => x.Handle(new(run.Id.Value, key, claimant), CancellationToken.None))
                .Should().ThrowAsync<NotFoundException>();
        }
    }
}
