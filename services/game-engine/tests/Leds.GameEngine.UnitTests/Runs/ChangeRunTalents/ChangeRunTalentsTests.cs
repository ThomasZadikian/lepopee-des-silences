using Leds.GameEngine.Application.Runs.Dtos;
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
    public void SatyrHasTwoValidatedRoutesAndOnePendingRouteWithoutUnapprovedFinal()
    {
        var tree = HeroTalentTrees.For("character.thomas");
        tree.Should().NotBeNull();
        tree!.Innate.Name.Should().Be("Souffle de mana");
        tree.Branches.Should().HaveCount(3);
        tree.Branches.Select(branch=>branch.Talents.Count).Should().Equal(5,5,5);
        tree.Capstone.Should().BeNull();
        tree.Heroic.Should().BeNull();
    }

    [Fact]
    public async Task PorteurTalentProjectionPublishesEarthBranchAndPerceNuit()
    {
        var (run, hero, _, _) = FreshParty();
        var handler = new ChangeRunTalentsCommandHandler(Repo(run).Object);
        string[] selectedKeys = ["porteur.earth.1", "porteur.earth.2"];

        var response = await handler.Handle(new(run.Id.Value, hero.CharacterId, selectedKeys, run.PlayerId), default);

        var member = response.Run.Party!.Members.Single(m => m.Id == hero.CharacterId);
        member.TalentKeys.Should().Equal(selectedKeys);
        member.TalentTree.Should().NotBeNull();
        var tree = member.TalentTree!;
        tree.Innate.Key.Should().Be(PorteurInnate.Key);
        tree.Innate.Description.Should().Contain("statistique d’attaque la plus élevée").And.Contain("50 %");
        tree.Branches.Select(branch => branch.Name).Should().Equal("Maîtrise du feu", "Maîtrise de la terre", "Maîtrise du vent");
        var rupture = tree.Branches.Single(branch => branch.Name == "Maîtrise de la terre").Talents;
        rupture[0].Key.Should().Be(selectedKeys[0]);
        rupture[0].Name.Should().Be("Mur de terre");
        rupture[0].Description.Should().Contain("20 % de défense physique");
        rupture[1].Key.Should().Be(selectedKeys[1]);
        rupture[1].Name.Should().Be("Perce-sol");
        rupture[1].Description.Should().Contain("Faiblesse");
        rupture[3].Description.Should().Contain("10");
        tree.Capstone.Should().BeNull();
        tree.Heroic.Should().BeNull();
    }

    [Fact]
    public void MixedRingsUnlockTheFinalWithoutChangingWhichEffectEachKeyGrants()
    {
        var tree = HeroTalentTrees.PorteurBeforeEarth;
        string[] mixed = ["porteur.rupture.1", "porteur.fire.2", "porteur.rupture.3",
            "porteur.deni.4", "porteur.deni.5", "porteur.final"];
        tree.ValidateSelection(mixed[..5]).Should().Equal(mixed);
        tree.ValidateSelection(mixed).Should().Equal(mixed);
        mixed[3] = "porteur.rupture.4";
        tree.ValidateSelection(mixed).Should().Equal(mixed);
        mixed[1] = "porteur.rupture.2";
        tree.ValidateSelection(mixed.Reverse().ToArray()).Should().Equal(mixed);
        HeroTalentTrees.CounterGuardFor(mixed).Should().Be(CounterGuardTalents.Designation
            | CounterGuardTalents.DelayedRiposte | CounterGuardTalents.DoubleRiposte
            | CounterGuardTalents.CollectiveRearProtection | CounterGuardTalents.LastBastion | CounterGuardTalents.Frenzy);
    }

    [Theory]
    [InlineData("character.player.self", "porteur.final")]
    [InlineData("character.mina", "mina.final")]
    [InlineData("character.mane", "mane.final")]
    [InlineData("character.thomas", "thomas.final")]
    public void FifthClassicRankDoesNotGrantRetiredEndgame(string hero,string retired)
    {
        var tree = HeroTalentTrees.For(hero)!;
        var classic = tree.Rings.Select(ring => ring[0].Talent.Key).ToArray();
        tree.Capstone.Should().BeNull();tree.Heroic.Should().BeNull();tree.HeroicContinuation.Should().BeNull();
        tree.ValidateSelection(classic[..4]).Should().Equal(classic[..4]);
        tree.ValidateSelection(classic).Should().Equal(classic);
        FluentActions.Invoking(()=>tree.ValidateSelection([..classic,retired])).Should().Throw<ConflictException>();
        if(hero=="character.player.self")
            FluentActions.Invoking(()=>tree.ValidateSelection([..classic,"porteur.heroic.1"])).Should().Throw<ConflictException>();
    }

    [Theory]
    [InlineData("character.player.self","porteur.final",2)]
    [InlineData("character.mina","mina.final",0)]
    [InlineData("character.mane","mane.final",0)]
    public void HistoricalEndgameRefundsOnlyPaidHeroicRanks(string owner,string final,int heroic)
    {
        var xp=new Leds.GameEngine.Application.Progression.JourneyExperience();
        xp.Discover("endgame-migration",Leds.GameEngine.Application.Progression.DiscoveryKind.Quest,[owner],100000);
        var snapshot=xp.Export()!;
        var classic=HeroTalentTrees.For(owner)!.Rings.Select(r=>r[0].Talent.Key).ToArray();
        var old=classic.Append(final).Concat(Enumerable.Range(1,heroic).Select(i=>$"porteur.heroic.{i}")).ToArray();
        var legacy=snapshot with {Heroes=[snapshot.Heroes[0] with {Talents=old,Available=snapshot.Heroes[0].Available-5-heroic}]};
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(legacy);
        var plan=restored.PlanTalents(owner);
        plan.Hero.Talents.Should().Equal(classic);plan.Hero.Available.Should().Be(snapshot.Heroes[0].Available-5);
        plan.Hero.Total.Should().Be(snapshot.Heroes[0].Total);plan.Level.Should().Be(6);plan.Choices.Should().BeEmpty();
        restored.Export()!.Receipts.Should().Equal(snapshot.Receipts);
        Leds.GameEngine.Application.Progression.JourneyExperience.Valid(restored.Export()).Should().BeTrue();
        var forged=legacy with {Heroes=[legacy.Heroes[0] with {Available=99}]};
        Leds.GameEngine.Application.Progression.JourneyExperience.Valid(forged).Should().BeFalse();
    }

    [Fact]
    public void MixedRingsRejectDuplicatesGapsDependenciesAndInventedSlots()
    {
        var mina = HeroTalentTrees.For("character.mina")!;
        mina.ValidateSelection(["mina.wind.2", "mina.earth.1"]).Should()
            .Equal("mina.earth.1", "mina.wind.2");
        string[][] invalid = [
            ["mina.the-world.1", "mina.killer-queen.1"],
            ["mina.killer-queen.1", "mina.the-world.3"],
            ["mina.the-world.1", "mina.killer-queen.2"],
            ["mina.killer-queen.1", "mina.future.2"],
            ["mina.killer-queen.1", "mina.final"]
        ];
        foreach (var selection in invalid)
            FluentActions.Invoking(() => mina.ValidateSelection(selection)).Should().Throw<ConflictException>();
    }

    [Fact]
    public void EveryValidPartialPorteurSelectionCanReachTheFifthRing()
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        IReadOnlyList<string[]> prefixes = [Array.Empty<string>()];
        foreach (var ring in tree.Rings)
        {
            var next = new List<string[]>();
            foreach (var prefix in prefixes)
            {
                var extensions = ring.Where(slot => slot.Requires.All(prefix.Contains)).ToArray();
                extensions.Should().NotBeEmpty($"no valid Porteur sequence should end at {string.Join(", ", prefix)}");
                foreach (var slot in extensions)
                {
                    string[] extension = [.. prefix, slot.Talent.Key];
                    tree.ValidateSelection(extension).Should().Equal(extension);
                    next.Add(extension);
                }
            }

            prefixes = next;
        }
    }

    [Fact]
    public async Task ClassicSelectionAppliesTheSameBonusOutsideAndInsideCombat()
    {
        const int level=6, bonus=50, maxVitality=150;
        var (run, hero, mina, _) = FreshParty();
        var stats = hero.StatBlock;
        run.ReplacePlayerStats(stats.MaxVitality, stats.Mana, stats.Charge, stats.AttackPower, stats.Defense,
            stats.Speed, stats.Focus, stats.MagicAttack, stats.MagicDefense, 0);
        var tree = HeroTalentTrees.For(hero.DefinitionKey)!;
        var selected = new[] { "porteur.earth.1", "porteur.fire.2", "porteur.fire.3",
            "porteur.earth.4", "porteur.wind.5" };
        var handler = new ChangeRunTalentsCommandHandler(Repo(run).Object);
        var response = await handler.Handle(new(run.Id.Value, hero.CharacterId, selected, run.PlayerId), default);

        var projected = response.Run.Party!.Members.Single(m => m.Id == hero.CharacterId);
        projected.CombatLevel.Should().Be(level);
        projected.MaxVitality.Should().Be(maxVitality);
        projected.MaxMana.Should().Be(CombatTalentProgression.Scale(50, bonus));
        response.Run.PlayerState!.MaxVitality.Should().Be(projected.MaxVitality);
        response.Run.PlayerState.MaxMana.Should().Be(projected.MaxMana);
        response.Run.PlayerState.CurrentVitality.Should().Be(projected.CurrentVitality);
        response.Run.PlayerState.Mana.Should().Be(projected.Mana);
        var projectedVitality = projected.CombatStats!.Single(stat => stat.Stat == "MaxVitality");
        projectedVitality.Talents.Should().Be(bonus);
        projectedVitality.Total.Should().Be(maxVitality);

        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var runWithoutTalents = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        var removed = await new ChangeRunTalentsCommandHandler(Repo(runWithoutTalents).Object)
            .Handle(new(runWithoutTalents.Id.Value, hero.CharacterId, [], runWithoutTalents.PlayerId), default);
        var unscaled = removed.Run.Party!.Members.Single(m => m.Id == hero.CharacterId);
        unscaled.MaxVitality.Should().Be(100);
        unscaled.CurrentVitality.Should().Be(restored.PlayerState.CurrentVitality);
        unscaled.Mana.Should().Be(restored.PlayerState.Mana);

        // A pre-refit run still carrying a final and heroic key must not restore them in a new battle.
        restored.PlayerSnapshot!.Characters.First().ReplaceTalentKeys([..selected,"porteur.final","porteur.heroic.1"]);
        RunDto.FromDomain(restored).Party!.Members.First().TalentKeys.Should().Equal(selected);
        RunDto.FromDomain(restored).Party!.Members.First().CombatLevel.Should().Be(6);
        var node = restored.CurrentRoom.AvailableNodes.First();
        restored.SelectNode(node.Id.Value);
        var enemy = Combatant.CreateEnemy("e", "Ennemi", "guard", 100);
        var heroActor = Actor(hero);
        heroActor.ApplyVitalityDamage(heroActor.CurrentVitality - restored.PlayerState.CurrentVitality);
        var battle = new TacticalCombatFactory().CreateFromRoster(CombatId.New(), new CombatRoster(
            [heroActor, Actor(mina)], [enemy],
            false, false, false, 0, false, 0, false, false, false, false, false, false, false, null),
            restored.CurrentRoom, node.Id, restored, DateTime.UtcNow);
        restored.PlayerSnapshot!.Characters.First().TalentKeys.Should().Equal(selected);
        battle.CounterGuardUpgrades.Should().Be(CounterGuardTalents.None);
        restored.StartTacticalCombat(battle);
        var opening = TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(ally => ally.Combatant.Id == heroActor.Id.Value);
        opening.Level.Should().Be(level);
        opening.TalentStatBonusPercent.Should().Be(bonus);
        opening.Combatant.MaxVitality.Should().Be(maxVitality);
        opening.Combatant.CurrentVitality.Should().Be(projected.CurrentVitality);

        var reopened = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(restored));
        var resumed = reopened.ActiveTacticalCombat!.CounterGuardPorteur!;
        resumed.MaxVitality.Should().Be(maxVitality); // The original scale is not applied twice on reload.
        reopened.SyncProtagonistCombatResources(resumed);
        reopened.PlayerState.CurrentVitality.Should().Be(restored.PlayerState.CurrentVitality); // Stored resource stays unscaled.
        RunDto.FromDomain(reopened).Party!.Members.Single(m => m.Id == hero.CharacterId)
            .CurrentVitality.Should().Be(projected.CurrentVitality);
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
        var thomas = run.PlayerSnapshot!.Characters.Single(member => member.DefinitionKey == "character.thomas");
        var repo = Repo(run);
        var handler = new ChangeRunTalentsCommandHandler(repo.Object);
        var set = HeroTalentTrees.For(mane.DefinitionKey)!.Branches[0].Talents.Select(n => n.Key).ToArray();
        await handler.Handle(new(run.Id.Value, mane.CharacterId, set, run.PlayerId), default);
        var restored = RunPersistenceMapper.ToDomain(RunPersistenceMapper.ToEntity(run));
        restored.PlayerSnapshot!.Characters.Single(m=>m.CharacterId==mane.CharacterId).ReplaceTalentKeys([..set,ManeTalents.Final]);
        var node = restored.CurrentRoom.AvailableNodes.First();
        restored.SelectNode(node.Id.Value);
        var battle = new TacticalCombatFactory().CreateFromRoster(CombatId.New(), new CombatRoster(
            [Actor(hero), Actor(mina), Actor(mane), Actor(thomas)], [Combatant.CreateEnemy("e", "Ennemi", "guard", 100,
                skills: [CombatantSkill.Create("skill.enemy.authored", "Technique ennemie", "Damage", "SingleEnemy", "Damage", 0, 0, 4, emotionalRegister: "Neutral")])],
            false, false, false, 0, false, 0, false, false, false, false, false, false, false, null),
            restored.CurrentRoom, node.Id, restored, DateTime.UtcNow);
        restored.StartTacticalCombat(battle);
        var dto = TacticalCombatRuntimeDto.FromDomain(battle);
        var combatMane = dto.Allies.Single(member => member.Combatant.SourceDefinitionKey == "character.mane");
        combatMane.Level.Should().Be(6);
        combatMane.TalentStatBonusPercent.Should().Be(50);
        combatMane.Combatant.Skills.Select(skill => skill.DisplayName).Should().BeEquivalentTo("Prière", "Halo de lumière");
        combatMane.BasicAttack!.Category.Should().Be("Physical");
        var combatMina = dto.Allies.Single(member => member.Combatant.SourceDefinitionKey == "character.mina");
        combatMina.BasicAttack!.Category.Should().Be("Physical");
        combatMina.Combatant.Skills.Should().ContainSingle(skill => skill.Key == MinaCombatKit.StandProud)
            .Which.Category.Should().Be("Physical");
        dto.Allies.Single(member => member.Combatant.SourceDefinitionKey == "character.thomas").Combatant.Skills
            .Should().ContainSingle(skill => skill.Key == SatyrTalents.ManaBreath);
        var combatPorteur = dto.Allies.Single(member => member.Combatant.SourceDefinitionKey == "character.player.self");
        combatPorteur.Level.Should().Be(1);
        dto.CounterGuard.Should().BeNull();
        combatPorteur.Combatant.Skills.Should().ContainSingle(skill => skill.Key == PorteurInnate.Key)
            .Which.Category.Should().Be("Magic");
        battle.CounterGuardUnavailableReason(combatPorteur.Combatant.Id).Should().NotBeNull();
        dto.Allies.SelectMany(member => member.Combatant.Skills)
            .Should().NotContain(skill => skill.Key == "skill.retired.test");
        dto.Allies.Concat(dto.Enemies).Should().OnlyContain(member =>
            member.BasicGuard != null && member.BasicGuard.Key == TacticalBasicGuard.Key
            && member.BasicGuard.EffectiveManaCost == 0);
        dto.Allies.SelectMany(member => member.Combatant.Skills)
            .Should().NotContain(skill => skill.Key == TacticalBasicGuard.LegacyKey);
        dto.Enemies.SelectMany(member => member.Combatant.Skills)
            .Should().Contain(skill => skill.Key == "skill.enemy.authored");
        handler = new(Repo(restored).Object);
        await FluentActions.Awaiting(() => handler.Handle(new(restored.Id.Value, mane.CharacterId, [], restored.PlayerId), default))
            .Should().ThrowAsync<ConflictException>();
        await FluentActions.Awaiting(() => handler.Handle(new(restored.Id.Value, mane.CharacterId, [], Guid.NewGuid()), default))
            .Should().ThrowAsync<NotFoundException>();
    }

    private static Combatant Actor(RunCharacterSnapshot member) =>
        Combatant.CreateAlly(member.DefinitionKey, member.DisplayName, "guard", member.StatBlock.MaxVitality,
            characterInstanceId: member.CharacterId, sourceDefinitionKey: member.DefinitionKey,
            skills: member.DefinitionKey != "character.player.self" ? [] :
            [
                CombatantSkill.Create("skill.retired.test", "Ancien sort injecté", "Damage", "SingleEnemy", "Damage", 0, 0, 5, emotionalRegister: "Neutral"),
                CombatantSkill.Create("skill.basic.guard", "Garde", "Guard", "Self", "Guard", 0, 0, 5, emotionalRegister: "Neutral")
            ]);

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
        var thomas = Member("character.thomas", "Thomas");
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur", [hero, mina, mane, thomas], DateTimeOffset.UtcNow));
        return (run, hero, mina, mane);
    }

    private static RunCharacterSnapshot Member(string key, string name) =>
        RunCharacterSnapshot.Create(Guid.NewGuid(), key, name,
            RunCharacterStatSnapshot.Create(100, 12, 7, 0, 10, 10, 0, 50, 0), [], emotionalRegisterCode: "Neutral");
}
