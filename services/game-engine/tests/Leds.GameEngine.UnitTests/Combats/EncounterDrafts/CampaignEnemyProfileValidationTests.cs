using FluentAssertions;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.UnitTests.Combats.EncounterDrafts;

public sealed class CampaignEnemyProfileValidationTests
{
    [Theory]
    [InlineData("blank-key")]
    [InlineData("developer-key")]
    [InlineData("duplicate-key")]
    [InlineData("zero-health")]
    [InlineData("negative-guard")]
    [InlineData("invalid-rank")]
    [InlineData("missing-innate")]
    [InlineData("empty-innate")]
    [InlineData("short-tree")]
    [InlineData("duplicate-branch")]
    [InlineData("negative-risk")]
    [InlineData("inverted-risk")]
    [InlineData("zero-level")]
    [InlineData("inverted-level")]
    [InlineData("above-maximum")]
    public void InvalidCampaignConfigurationIsRejectedBeforeEncounterCreation(string issue)
    {
        var profile = InnateOnly();
        CampaignEnemyProfile[] profiles = [profile];
        switch (issue)
        {
            case "blank-key": profile.EnemyKey = " "; break;
            case "developer-key": profile.EnemyKey = "Developer.debug"; break;
            case "duplicate-key": profiles = [profile, InnateOnly("ENEMY.FIXTURE")]; break;
            case "zero-health": profile.MaxVitality = 0; break;
            case "negative-guard": profile.StartingGuard = -1; break;
            case "invalid-rank": profile.InitialRank = (SideBattleRank)99; break;
            case "missing-innate": profile.Innate = null; break;
            case "empty-innate": profile.Innate = new("Innate", "Detail", []); break;
            case "short-tree": profile.Branches = [new("Branch", [], Talent("Final"))]; break;
            case "duplicate-branch": profile.Branches = [Branch("Reach"), Branch("REACH")]; break;
            case "negative-risk": profile.Bands = [new(-1, 2, 1, 1)]; break;
            case "inverted-risk": profile.Bands = [new(4, 2, 1, 1)]; break;
            case "zero-level": profile.Bands = [new(0, 2, 0, 1)]; break;
            case "inverted-level": profile.Bands = [new(0, 2, 2, 1)]; break;
            case "above-maximum": profile.Bands = [new(0, 2, 1, 2)]; break;
        }
        var create = () => new CampaignEnemyProfiles(profiles);
        create.Should().Throw<InvalidOperationException>().WithMessage("*invalid identity, statistics, tree or risk band*");
    }

    [Fact]
    public void RiskBandsCannotOverlapAtInclusiveBoundary()
    {
        var profile = InnateOnly();
        profile.Bands = [new(4, 8, 1, 1), new(0, 4, 1, 1)];
        var create = () => new CampaignEnemyProfiles([profile]);
        create.Should().Throw<InvalidOperationException>().WithMessage("*overlapping risk bands*");
    }

    [Theory]
    [InlineData("blank-branch", "missing branch name")]
    [InlineData("too-few-skills", "must have three techniques")]
    [InlineData("blank-talent", "must have a name and a description")]
    [InlineData("blank-description", "must have a name and a description")]
    [InlineData("unknown-removal", "cannot replace missing skill")]
    [InlineData("blank-grant", "invalid or duplicate skill")]
    [InlineData("duplicate-grant", "invalid or duplicate skill")]
    [InlineData("training-grant", "invalid or duplicate skill")]
    [InlineData("empty-loadout", "between one and three techniques")]
    [InlineData("too-many-skills", "between one and three techniques")]
    public void InvalidTalentRecipeReportsTheSpecificReason(string issue, string reason)
    {
        var profile = InnateOnly();
        var branch = Branch("Reach");
        profile.Branches = [branch];
        switch (issue)
        {
            case "blank-branch": profile.Branches = [branch with { Name = " " }]; break;
            case "too-few-skills": profile.Branches = [branch with { Final = Talent("Final") }]; break;
            case "blank-talent": branch.Ranks[0] = new("", "Detail", ["skill.fixture.second"]); break;
            case "blank-description": branch.Ranks[0] = new("First", " ", ["skill.fixture.second"]); break;
            case "unknown-removal": branch.Ranks[0] = new("First", "Detail", Remove: ["unknown"]); break;
            case "blank-grant": branch.Ranks[0] = new("First", "Detail", [" "]); break;
            case "duplicate-grant": branch.Ranks[0] = new("First", "Detail", ["SKILL.FIXTURE.STRIKE"]); break;
            case "training-grant": branch.Ranks[0] = new("First", "Detail", ["skill.training.demo"]); break;
            case "empty-loadout": branch.Ranks[0] = new("First", "Detail", Remove: ["skill.fixture.strike"]); break;
            case "too-many-skills": branch.Ranks[0] = new("First", "Detail", ["second", "third", "fourth"]); break;
        }
        var create = () => new CampaignEnemyProfiles([profile]);
        create.Should().Throw<InvalidOperationException>().WithMessage($"*{reason}*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(17)]
    public void InnateOnlyPrologueMonsterCannotGainUnavailableTalents(int requestedLevel)
    {
        var profile = InnateOnly();
        var profiles = new CampaignEnemyProfiles([profile]);
        var build = profiles.Select("ENEMY.FIXTURE", ["SKILL.FIXTURE.STRIKE"], (int)RiskTier.Unrated,
            "seed", Guid.Empty, Guid.Empty, 0, heroLevel: 7, fixedLevel: requestedLevel);
        build.Should().NotBeNull();
        build!.Talents.Progression.Level.Should().Be(1);
        build.Talents.BranchName.Should().BeNull();
        build.SkillKeys.Should().Equal("skill.fixture.strike");
        build.MaxVitality.Should().Be(45);
        build.StartingGuard.Should().Be(9);
        build.StartingEvasion.Should().Be(2);
    }

    [Fact]
    public void UnknownMonsterDoesNotInventAProfile()
    {
        var profiles = new CampaignEnemyProfiles([InnateOnly()]);
        profiles.Select("enemy.unknown", [], 0, "seed", Guid.Empty, Guid.Empty, 0).Should().BeNull();
    }

    private static CampaignEnemyProfile InnateOnly(string key = "enemy.fixture") => new()
    {
        EnemyKey = key, MaxVitality = 45, StartingGuard = 9, StartingEvasion = 2,
        InitialRank = SideBattleRank.Middle, Innate = new("Strike", "Basic attack", ["skill.fixture.strike"])
    };

    private static CampaignEnemyTalent Talent(string name) => new(name, "Description");

    private static CampaignEnemyBranch Branch(string name) => new(name,
        [new("First", "Grants a second attack", ["skill.fixture.second"]), Talent("Second"), Talent("Third"),
            Talent("Fourth"), Talent("Fifth")], new("Final", "Grants the final attack", ["skill.fixture.final"]));
}
