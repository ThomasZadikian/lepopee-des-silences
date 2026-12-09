using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.DevTools;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.DevTools;

public sealed class DeveloperEnemyTalentTrainingTests
{
    [Theory]
    [InlineData("dummy-1", 1, null, 0, "skill.training.dummy.strike")]
    [InlineData("dummy-effroi-2", 2, "Effroi", 1, "skill.training.dummy.creak")]
    [InlineData("dummy-rupture-4", 4, "Rupture", 3, "skill.training.dummy.strike")]
    [InlineData("dummy-deni-6", 6, "Déni", 5, "skill.training.dummy.brace")]
    [InlineData("dummy-effroi-7", 7, "Effroi", 5, "skill.training.dummy.spring")]
    [InlineData("dummy-rupture-7", 7, "Rupture", 5, "skill.training.dummy.spring")]
    [InlineData("dummy-deni-7", 7, "Déni", 5, "skill.training.dummy.spring")]
    public void RuntimeShowsOnlyActiveBuildAndTheEnemyUsesIt(string scenario, int level, string? branch,
        int rank, string expectedAction)
    {
        var combat = Open(scenario).RequireActiveTacticalCombat();
        var dummy = combat.Enemies.Single();
        var dto = CombatantRuntimeDto.FromDomain(dummy, 0, combat.EmotionalAffinityMatrix);
        dto.SourceDefinitionKey.Should().Be("developer.enemy.training-dummy");
        dto.Rarity.Should().Be("Common");
        dto.EnemyTalents!.Level.Should().Be(level);
        dto.EnemyTalents.BranchName.Should().Be(branch);
        dto.EnemyTalents.BranchRank.Should().Be(rank);
        dto.EnemyTalents.Talents.Should().HaveCount(1 + rank + (level == 7 ? 1 : 0));
        dummy.Skills.Should().Contain(skill => skill.Key == "skill.training.dummy.strike");
        dummy.Skills.Any(skill => skill.IsUltimate).Should().Be(level == 7);

        combat.AdvanceToNextCombatant();
        var result = new TacticalEnemyTurnDriver(new CombatSkillEffectResolver(), Mock.Of<IClock>(), [])
            .PlayWhileEnemyHasInitiative(combat);
        result.Events.Should().Contain(evt => evt.SkillKey == expectedAction);
        if (branch == "Déni") dummy.Guard.Should().BeGreaterThan(0);
        if (scenario == "dummy-rupture-4")
            dummy.Skills.Single().TacticalAreaShape.Should().Be(TacticalAreaShape.Cross);
    }

    [Theory]
    [InlineData("dummy-2")]
    [InlineData("dummy-effroi-1")]
    [InlineData("dummy-deni-8")]
    [InlineData("dummy-rupture-02")]
    [InlineData("dummy-effroi-rupture-7")]
    public void RejectsUnknownAndMixedBuilds(string scenario) =>
        DeveloperCombatTraining.AcceptsScenario(scenario).Should().BeFalse();

    [Theory]
    [InlineData("effroi")]
    [InlineData("rupture")]
    [InlineData("deni")]
    public void UnlocksOneBranchStepAtATimeWithoutChangingRarityOrVitality(string branch)
    {
        for (var level = 2; level <= 7; level++)
        {
            var combat = Open($"dummy-{branch}-{level}").RequireActiveTacticalCombat();
            var dto = CombatantRuntimeDto.FromDomain(combat.Enemies.Single(), 0, combat.EmotionalAffinityMatrix);

            dto.Rarity.Should().Be("Common");
            dto.MaxVitality.Should().Be(180);
            dto.EnemyTalents!.Talents.Count(talent => talent.Kind == "Innate").Should().Be(1);
            dto.EnemyTalents.Talents.Count(talent => talent.Kind == "Branch").Should().Be(Math.Min(level - 1, 5));
            dto.EnemyTalents.Talents.Count(talent => talent.Kind == "Final").Should().Be(level == 7 ? 1 : 0);
        }
    }

    [Fact]
    public void ReloadedCombatKeepsTheSameBuildAndItsRealSkills()
    {
        var run = Open("dummy-effroi-7");
        var before = run.RequireActiveTacticalCombat();
        var after = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run)).RequireActiveTacticalCombat();

        var original = CombatantRuntimeDto.FromDomain(before.Enemies.Single(), 0, before.EmotionalAffinityMatrix);
        var reloaded = CombatantRuntimeDto.FromDomain(after.Enemies.Single(), 0, after.EmotionalAffinityMatrix);
        reloaded.EnemyTalents.Should().BeEquivalentTo(original.EnemyTalents);
        reloaded.Skills.Should().BeEquivalentTo(original.Skills);
        after.Enemies.Single().Skills.Single(skill => skill.IsUltimate).StatusEffects.Should().ContainSingle();
    }

    private static Run Open(string scenario) =>
        DeveloperCombatTraining.Create(Guid.NewGuid(), "Compte", new PlayerRunSnapshotCharacter(
            Guid.NewGuid(), "character.player.self", "Porteur",
            new PlayerRunSnapshotCharacterStats(200, 99, 99, 0, 99, 99, 99, 0, 0), []), scenario,
            new DateTimeOffset(2026, 12, 9, 8, 0, 0, TimeSpan.Zero));
}
