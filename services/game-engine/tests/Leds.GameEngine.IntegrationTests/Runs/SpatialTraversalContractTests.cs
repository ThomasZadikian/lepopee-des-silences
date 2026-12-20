using FluentAssertions;
using Leds.GameEngine.Application.Runs.GetRunById;
using System.Net;
using System.Net.Http.Json;

namespace Leds.GameEngine.IntegrationTests.Runs;

// Actual encounter resolution, turns, rewards and the threshold duel have their own
// SpatialRunHall* integration fixtures. No test needs to select a map node to reach them.
[Collection("GameEngineApi")]
public sealed class SpatialTraversalContractTests(GameEngineApiFactory factory) : RunIntegrationTestBase(factory)
{
    [Theory]
    [InlineData("resume")]
    [InlineData("progress")]
    [InlineData("exit-mid-room")]
    [InlineData("save-and-exit")]
    [InlineData("current-event/resolve")]
    [InlineData("current-event/choice")]
    public async Task Legacy_actions_cannot_advance_reset_or_suspend_a_walk(string path)
    {
        var run = (await StartRunAsync()).Run;
        var root = $"/api/v2/runs/{run.Id}";
        using var refused = await Client.PostAsJsonAsync($"{root}/{path}", new { ChoiceId = "listen" });
        refused.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await refused.Content.ReadAsStringAsync()).Should().Contain("spatial_action_required");
        var restored = (await Client.GetFromJsonAsync<GetRunByIdResponse>(root))!.Run;
        restored.CurrentRoom.Should().BeEquivalentTo(run.CurrentRoom);
        restored.Revision.Should().Be(run.Revision);
        restored.Status.Should().Be("Active");

        using var unknown = await Client.PostAsJsonAsync($"/api/v2/runs/{Guid.NewGuid()}/{path}", new { ChoiceId = "listen" });
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
