using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Moq;

namespace Leds.GameEngine.UnitTests.Runs.ChangeRunTalents;

public sealed class ChangeRunTalentsTests
{
    [Fact]
    public void ThomasHasExactlyTwoBranchesAndNoInventedCapstone()
    {
        var tree = HeroTalentTrees.For("character.thomas");
        tree.Should().NotBeNull();
        tree!.Innate.Name.Should().Be("Analyste");
        tree.Branches.Should().HaveCount(2);
        tree.Branches.Should().OnlyContain(branch => branch.Talents.Count == 5);
        tree.Capstone.Should().BeNull();
    }

    [Fact]
    public async Task SelectionChangesOnlyTheRunAndSurvivesPersistence()
    {
        var (run, hero, mina, mane) = FreshParty();
        var repo = Repo(run);
        var handler = new ChangeRunTalentsCommandHandler(repo.Object);
        var keys = HeroTalentTrees.For(mina.DefinitionKey)!.Branches[0].Talents.Take(4).Select(n => n.Key).ToArray();
        var response = await handler.Handle(new(run.Id.Value, mina.CharacterId, keys.Reverse().ToArray(), run.PlayerId), default);
        response.Run.Party!.Members.Single(m => m.Id == mina.CharacterId).TalentKeys.Should().Equal(keys);
        hero.TalentKeys.Should().BeEmpty();
        mane.TalentKeys.Should().BeEmpty();

        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var restoredMina = restored.PlayerSnapshot!.Characters.Single(m => m.CharacterId == mina.CharacterId);
        restoredMina.TalentKeys.Should().Equal(keys);
        restoredMina.CurrentVitality.Should().Be(mina.CurrentVitality);
        handler = new(Repo(restored).Object);
        await handler.Handle(new(restored.Id.Value, mina.CharacterId, [], restored.PlayerId), default);
        restoredMina.TalentKeys.Should().BeEmpty();
    }

    [Theory]
    [InlineData("mina.killer-queen.2")]
    [InlineData("mina.final")]
    [InlineData("mina.killer-queen.1", "mina.the-world.1")]
    [InlineData("mina.killer-queen.1", "mina.killer-queen.1")]
    [InlineData("mane.branch-1.1")]
    public async Task InvalidSelectionsAreRejectedWithoutWriting(params string[] invalid)
    {
        var (run, _, mina, _) = FreshParty();
        var repo = Repo(run);
        var handler = new ChangeRunTalentsCommandHandler(repo.Object);
        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, mina.CharacterId, invalid, run.PlayerId), default))
            .Should().ThrowAsync<ConflictException>();
        repo.Verify(repository => repository.UpdateAsync(It.IsAny<Run>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task NormalBattleInstallsOnlyTheSelectedBranchAndLocksTheCarnet()
    {
        var (run, hero, mina, mane) = FreshParty();
        var repo = Repo(run);
        var handler = new ChangeRunTalentsCommandHandler(repo.Object);
        var set = HeroTalentTrees.For(mane.DefinitionKey)!.Branches[0].Talents.Select(n => n.Key).Append("mane.final").ToArray();
        await handler.Handle(new(run.Id.Value, mane.CharacterId, set, run.PlayerId), default);
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var node = restored.CurrentRoom.AvailableNodes.First();
        restored.SelectNode(node.Id.Value);
        var battle = new TacticalCombatFactory().CreateFromRoster(CombatId.New(), new CombatRoster(
            [Actor(hero), Actor(mina), Actor(mane)], [Combatant.CreateEnemy("e", "Ennemi", "guard", 100)],
            false, false, false, 0, false, 0, false, false, false, false, false, false, false, null),
            restored.CurrentRoom, node.Id, restored, DateTime.UtcNow);
        restored.StartTacticalCombat(battle);
        var dto = TacticalCombatRuntimeDto.FromDomain(battle);
        var combatMane = dto.Allies.Single(member => member.Combatant.DisplayName == "Mané");
        combatMane.Level.Should().Be(7);
        combatMane.TalentStatBonusPercent.Should().Be(60);
        combatMane.Combatant.Skills.Select(skill => skill.DisplayName).Should().BeEquivalentTo("Compassion", "Vengeance", "Jugement");
        dto.Allies.Single(member => member.Combatant.DisplayName == "Mina").Combatant.Skills
            .Should().ContainSingle(skill => skill.Key == MinaCombatKit.StandProud);
        handler = new(Repo(restored).Object);
        await FluentActions.Awaiting(() => handler.Handle(new(restored.Id.Value, mane.CharacterId, [], restored.PlayerId), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => handler.Handle(new(restored.Id.Value, mane.CharacterId, [], Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    private static Combatant Actor(RunCharacterSnapshot member) =>
        Combatant.CreateAlly(member.DefinitionKey, member.DisplayName, "guard", member.StatBlock.MaxVitality,
            characterInstanceId: member.CharacterId, sourceDefinitionKey: member.DefinitionKey);

    private static Mock<IRunRepository> Repo(Run run)
    {
        var mock = new Mock<IRunRepository>();
        mock.Setup(r => r.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        return mock;
    }

    private static (Run, RunCharacterSnapshot, RunCharacterSnapshot, RunCharacterSnapshot) FreshParty()
    {
        var run = TestGameEngineFactory.CreateRun();
        var hero = Member("character.player.self", "Le Porteur");
        var mina = Member("character.mina", "Mina");
        var mane = Member("character.mane", "Mané");
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur", [hero, mina, mane], DateTimeOffset.UtcNow));
        return (run, hero, mina, mane);
    }

    private static RunCharacterSnapshot Member(string key, string name) =>
        RunCharacterSnapshot.Create(Guid.NewGuid(), key, name,
            RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 50, 0), [], emotionalRegisterCode: "Neutral");
}
