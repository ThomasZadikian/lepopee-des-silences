using FluentAssertions;
using Leds.GameEngine.Domain.Runs.Spatial;

namespace Leds.GameEngine.UnitTests.Runs.Spatial;

public sealed class SpatialMovementStateTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;
    private static readonly Guid FirstId = new("11111111-1111-4111-8111-111111111111");
    private static readonly Guid SecondId = new("22222222-2222-4222-8222-222222222222");

    private static SpatialMovementState Scene() =>
        SpatialMovementState.At(new SpatialNavigationGrid(6, 6, [new(4, 4)]), new(0, 0), 2, 1, 2);

    [Fact]
    public void Read_projects_time_without_advancing_revision_or_clearing_an_accepted_walk()
    {
        var scene = Scene();
        var moving = scene.Move(new(3, 0), FirstId, Start, 0, 2);
        moving.Result.Should().Be(SpatialMovementResult.Accepted);
        moving.State.Project(Start.AddMilliseconds(600)).LastReachedCell.Should().Be(new SpatialCell(1, 0));
        moving.State.Project(Start.AddSeconds(3)).HasArrived.Should().BeTrue();
        moving.State.ActiveWalk.Should().NotBeNull();
        moving.State.StableCell.Should().Be(new SpatialCell(0, 0));
        moving.State.Revision.Should().Be(1);
        scene.Revision.Should().Be(0);
    }

    [Fact]
    public void Retarget_uses_last_complete_cell_and_cancellation_of_an_older_walk_is_ignored()
    {
        var moving = Scene().Move(new(3, 0), FirstId, Start, 0, 2).State;
        var redirected = moving.Move(new(1, 3), SecondId, Start.AddMilliseconds(750), 1, 2).State;
        redirected.ActiveWalk!.Cells[0].Should().Be(new SpatialCell(1, 0));
        redirected.Revision.Should().Be(2);

        var lateStop = redirected.Stop(FirstId, Start.AddSeconds(1), 1, 2);
        lateStop.Result.Should().Be(SpatialMovementResult.ObsoleteStop);
        lateStop.State.Should().BeSameAs(redirected);
        var stopped = redirected.Stop(SecondId, Start.AddMilliseconds(1400), 2, 2);
        stopped.Result.Should().Be(SpatialMovementResult.Accepted);
        stopped.State.StableCell.Should().Be(new SpatialCell(1, 1));
        stopped.State.ActiveWalk.Should().BeNull();
        stopped.State.Revision.Should().Be(3);
    }

    [Fact]
    public void Stale_and_blocked_commands_leave_the_current_walk_untouched()
    {
        var moving = Scene().Move(new(3, 0), FirstId, Start, 0, 2).State;
        var input = Start.AddMilliseconds(250);
        moving.Move(new(4, 4), SecondId, input, 1, 2).Result.Should().Be(SpatialMovementResult.Unreachable);
        moving.Move(new(2, 0), SecondId, input, 0, 2).Result.Should().Be(SpatialMovementResult.StaleRevision);
        moving.Move(new(2, 0), SecondId, input, 1, 1).Result.Should().Be(SpatialMovementResult.StaleGeometry);
        moving.Move(new(2, 0), Guid.Empty, input, 1, 2).Result.Should().Be(SpatialMovementResult.InvalidMovementId);
        moving.Stop(FirstId, input, 0, 2).State.Should().BeSameAs(moving);
        moving.Project(Start.AddSeconds(2)).LastReachedCell.Should().Be(new SpatialCell(3, 0));
    }

    [Fact]
    public void Same_cell_is_a_no_op_at_rest_and_an_explicit_stop_while_walking()
    {
        var scene = Scene();
        scene.Move(new(0, 0), FirstId, Start, 0, 2).Result.Should().Be(SpatialMovementResult.Unchanged);
        var moving = scene.Move(new(3, 0), FirstId, Start, 0, 2).State;
        var settled = moving.Move(new(1, 0), SecondId, Start.AddMilliseconds(750), 1, 2);
        settled.Result.Should().Be(SpatialMovementResult.Accepted);
        settled.State.StableCell.Should().Be(new SpatialCell(1, 0));
        settled.State.Project(Start.AddSeconds(1)).HasArrived.Should().BeTrue();
        settled.State.MovementId.Should().BeNull();
        settled.State.Revision.Should().Be(2);
    }
}
