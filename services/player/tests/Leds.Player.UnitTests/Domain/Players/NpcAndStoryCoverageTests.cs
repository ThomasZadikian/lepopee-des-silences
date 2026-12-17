using FluentAssertions;
using Leds.Player.Domain.Common;
using Leds.Player.Domain.Players;

namespace Leds.Player.UnitTests.Domain.Players;

public sealed class NpcAndStoryCoverageTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 27, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void MainStoryProgress_Advance_ShouldTrimValuesAndNormalizeBlankCheckpoint()
    {
        var progress = MainStoryProgress.CreateDefault();

        progress.Advance(" story.main ", " 1.0 ", " hall.entry ", "   ");

        progress.SequenceKey.Should().Be("story.main");
        progress.SequenceVersion.Should().Be("1.0");
        progress.StepKey.Should().Be("hall.entry");
        progress.CheckpointKey.Should().BeNull();
    }

    [Fact]
    public void MainStoryProgress_Advance_ShouldTrimNonBlankCheckpoint()
    {
        var progress = MainStoryProgress.CreateDefault();

        progress.Advance("story.main", "1.0", "hall.entry", " checkpoint.hall ");

        progress.CheckpointKey.Should().Be("checkpoint.hall");
    }

    [Theory]
    [InlineData("", "1", "step")]
    [InlineData("story", "", "step")]
    [InlineData("story", "1", "")]
    public void MainStoryProgress_Advance_ShouldRejectIncompleteIdentity(string sequence, string version, string step)
    {
        var progress = MainStoryProgress.CreateDefault();

        var act = () => progress.Advance(sequence, version, step, null);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_Advance_ShouldRejectCompletedStory()
    {
        var progress = MainStoryProgress.CreateDefault();
        progress.Complete();

        var act = () => progress.Advance("story", "1", "step", null);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_UnlockRoom_ShouldAddOnceAndRejectBlankKey()
    {
        var progress = MainStoryProgress.CreateDefault();

        progress.UnlockRoom(" room.hall ").Should().BeTrue();
        progress.UnlockRoom("ROOM.HALL").Should().BeFalse();
        progress.UnlockedRoomKeys.Should().ContainSingle().Which.Should().Be("room.hall");
        var act = () => progress.UnlockRoom("  ");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_RevealRoom_ShouldAddOnceAndRejectBlankKey()
    {
        var progress = MainStoryProgress.CreateDefault();

        progress.RevealRoom(" room.hospital ").Should().BeTrue();
        progress.RevealRoom("ROOM.HOSPITAL").Should().BeFalse();
        progress.VisibleRoomKeys.Should().ContainSingle().Which.Should().Be("room.hospital");
        var act = () => progress.RevealRoom("");
        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_Complete_ShouldUnlockFirstDifficultyButNeverDowngrade()
    {
        var fresh = MainStoryProgress.CreateDefault();
        fresh.Complete();
        fresh.HighestDifficultyLevelUnlocked.Should().Be(1);

        var advanced = MainStoryProgress.Rehydrate("story", "1", "end", null, false, 3, [], []);
        advanced.Complete();
        advanced.HighestDifficultyLevelUnlocked.Should().Be(3);
    }

    [Fact]
    public void MainStoryProgress_UnlockNextDifficulty_ShouldRequireCompletedStory()
    {
        var progress = MainStoryProgress.CreateDefault();

        var act = () => progress.UnlockNextDifficulty(1);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_UnlockNextDifficulty_ShouldIgnoreAlreadyUnlockedLevel()
    {
        var progress = MainStoryProgress.CreateDefault();
        progress.Complete();

        progress.UnlockNextDifficulty(1).Should().BeFalse();
        progress.HighestDifficultyLevelUnlocked.Should().Be(1);
    }

    [Fact]
    public void MainStoryProgress_UnlockNextDifficulty_ShouldRejectSkippedLevel()
    {
        var progress = MainStoryProgress.CreateDefault();
        progress.Complete();

        var act = () => progress.UnlockNextDifficulty(3);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void MainStoryProgress_UnlockNextDifficulty_ShouldUnlockSequentialLevel()
    {
        var progress = MainStoryProgress.CreateDefault();
        progress.Complete();

        progress.UnlockNextDifficulty(2).Should().BeTrue();
        progress.HighestDifficultyLevelUnlocked.Should().Be(2);
    }

    [Fact]
    public void PlayerProfile_AdvanceMainStory_ShouldBecomeNoOpAfterCompletion()
    {
        var profile = PlayerProfile.Create("Story Player", Now.AddHours(-1));
        profile.AdvanceMainStory(new MainStoryAdvance
        {
            SequenceKey = "story",
            SequenceVersion = "1",
            StepKey = "end",
            UnlockedRoomKeys = ["room.one"],
            VisibleRoomKeys = ["room.one"],
            Complete = true,
            Now = Now.AddMinutes(-1)
        });
        var completedAt = profile.UpdatedAtUtc;

        profile.AdvanceMainStory(new MainStoryAdvance
        {
            SequenceKey = "other",
            SequenceVersion = "2",
            StepKey = "ignored",
            UnlockedRoomKeys = ["room.two"],
            VisibleRoomKeys = ["room.two"],
            Complete = false,
            Now = Now
        });

        profile.MainStoryProgress.SequenceKey.Should().Be("story");
        profile.MainStoryProgress.UnlockedRoomKeys.Should().NotContain("room.two");
        profile.UpdatedAtUtc.Should().Be(completedAt);
    }

    [Fact]
    public void PlayerProfile_UnlockDifficultyLevel_ShouldOnlyTouchWhenLevelActuallyUnlocks()
    {
        var profile = PlayerProfile.Create("Difficulty Player", Now.AddHours(-1));
        profile.AdvanceMainStory(new MainStoryAdvance
        {
            SequenceKey = "story",
            SequenceVersion = "1",
            StepKey = "end",
            UnlockedRoomKeys = [],
            VisibleRoomKeys = [],
            Complete = true,
            Now = Now.AddMinutes(-2)
        });
        profile.UnlockDifficultyLevel(2, Now.AddMinutes(-1));
        var afterUnlock = profile.UpdatedAtUtc;

        profile.UnlockDifficultyLevel(2, Now);

        profile.MainStoryProgress.HighestDifficultyLevelUnlocked.Should().Be(2);
        profile.UpdatedAtUtc.Should().Be(afterUnlock);
    }
}
