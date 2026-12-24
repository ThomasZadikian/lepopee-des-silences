using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Typing;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class ThomasTalentsTests
{
    private static readonly CombatSkillEffectResolver Resolver = new();
    private static readonly EmotionalTypeProfileProvider Types = new();

    [Fact]
    public void ReanalysisDoublesPreviewAndDamageWithoutTreatingKnownSpeciesAsMarked()
    {
        var (run, battle, thomas, _, _, enemy) = Fight(0, hallDamageStats: true);
        var analyst = Skill(thomas, ThomasTalents.Analyst);
        run.LearnAnalyzedEnemy(enemy.SourceDefinitionKey);
        int Forecast() => TacticalCombatRuntimeDto.FromDomain(battle, run: run).Allies
            .Single(u => u.Combatant.Id == thomas.Id.Value).Combatant.Skills.Single(skill => skill.Key == analyst.Key)
            .TargetPreviews!.Single(p => p.TargetId == enemy.Id.Value).Amount;
        Forecast().Should().Be(15);
        var before = enemy.CurrentVitality;
        Resolver.Resolve(battle, thomas, analyst, [enemy]);
        (before - enemy.CurrentVitality).Should().Be(15);
        Forecast().Should().Be(30);
        before = enemy.CurrentVitality;
        Resolver.Resolve(battle, thomas, analyst, [enemy]);
        (before - enemy.CurrentVitality).Should().Be(30);
    }

    [Fact]
    public void EachLegalFourRankBuildCanEquipAnyOfThreeMajorTechniquesAndTheFinal()
    {
        var tree = Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.For("character.thomas")!;
        var prefixes = tree.Rings.Take(4).Aggregate(new List<string[]> { Array.Empty<string>() },
            (prefixes, rank) => prefixes.SelectMany(current => rank
                .Where(slot => slot.Requires.All(current.Contains)).Select(slot => current.Append(slot.Talent.Key).ToArray())).ToList());
        prefixes.Should().HaveCount(45);
        var majors = new[] { ThomasTalents.Erudition, ThomasTalents.Alteration, ThomasTalents.Alert };
        foreach (var prefix in prefixes)
        {
            ThomasTalents.Skills(prefix).Should().NotContain(skill => majors.Contains(skill.Key) || skill.Key == ThomasTalents.Synthesis);
            foreach (var choice in tree.Rings[4])
            {
                var full = tree.ValidateSelection([.. prefix, choice.Talent.Key, ThomasTalents.Final]);
                var skills = ThomasTalents.Skills(full);
                skills.Should().ContainSingle(skill => majors.Contains(skill.Key));
                skills.Should().Contain(skill => skill.Key == ThomasTalents.Synthesis);
                skills.Should().HaveCountLessThanOrEqualTo(4);
            }
        }
        tree.Heroic.Should().BeNull();
    }

    [Fact]
    public async Task SynthesisOnlyDamagesEnemiesThatWereMarkedBeforeTheCast()
    {
        var (run, battle, thomas, _, marked, fresh) = Fight(0, mixed: [
            ThomasTalents.Node(3, 1), ThomasTalents.Node(3, 2), ThomasTalents.Node(3, 3),
            ThomasTalents.Node(3, 4), ThomasTalents.Node(3, 5), ThomasTalents.Final
        ]);
        ThomasTalents.MarkAnalyzed(battle, thomas, marked, Skill(thomas, ThomasTalents.Analyst));
        var result = await Handler(run).Handle(new(run.Id.Value, ThomasTalents.Synthesis, null,
            ActorId: thomas.Id.Value), default);
        marked.CurrentVitality.Should().BeLessThan(marked.MaxVitality);
        fresh.CurrentVitality.Should().Be(fresh.MaxVitality);
        ThomasTalents.Effect(fresh, ThomasTalents.Analyzed).Should().NotBeNull();
        thomas.Mana.Should().Be(76);
        result.Combat.Allies.Single(u => u.Combatant.Id == thomas.Id.Value).Level.Should().Be(7);
    }

    [Fact]
    public void TacticalAlertOnlyWeakensMarkedOpponentsAndNotesDoNotRepeat()
    {
        var (_, battle, thomas, ally, marked, fresh) = Fight(0, mixed: [
            ThomasTalents.Node(3, 1), ThomasTalents.Node(3, 2), ThomasTalents.Node(3, 3),
            ThomasTalents.Node(3, 4), ThomasTalents.Node(3, 5)
        ]);
        var analyst = Skill(thomas, ThomasTalents.Analyst);
        Resolver.Resolve(battle, thomas, analyst, [marked]);
        thomas.Mana.Should().Be(94);
        thomas.Guard.Should().Be(4);
        Resolver.Resolve(battle, thomas, analyst, [marked]);
        thomas.Mana.Should().Be(86);
        thomas.Guard.Should().Be(4);
        ThomasTalents.Effect(thomas, ThomasTalents.Tempo).Should().NotBeNull();
        Resolver.Resolve(battle, thomas, Skill(thomas, ThomasTalents.Alert), [thomas]);
        ally.Guard.Should().Be(6);
        thomas.Guard.Should().Be(10);
        var strike = TacticalBasicAttack.For(marked);
        ThomasTalents.OutgoingMultiplier(battle, marked, ally, strike).Should().Be(.90m);
        ThomasTalents.OutgoingMultiplier(battle, fresh, ally, strike).Should().Be(1m);
        var before = ally.CurrentVitality + ally.Guard;
        Resolver.Resolve(battle, marked, strike, [ally]);
        (before - ally.CurrentVitality - ally.Guard).Should().Be((int)Math.Round(TacticalBasicAttack.DamageAgainst(marked,ally) * .90m,
            MidpointRounding.AwayFromZero));
    }

    [Fact]
    public void MixedScanAppliesSharedWeaknessWithoutEmpoweringThomasAndSurvivesReload()
    {
        var (run, battle, thomas, ally, enemy, _) = Fight(0, mixed: [
            ThomasTalents.Node(2, 1), ThomasTalents.Node(1, 2), ThomasTalents.Node(1, 3),
            ThomasTalents.Node(2, 4), ThomasTalents.Node(2, 5)
        ]);
        var analyst = Skill(thomas, ThomasTalents.Analyst);
        SideBattleTargeting.LegalCenters(battle, thomas, analyst).Should().Contain(ally);
        thomas.Skills.Should().Contain(skill => skill.Key == ThomasTalents.Alteration);
        thomas.Skills.Should().NotContain(skill => skill.Key == ThomasTalents.Link || skill.Key == ThomasTalents.Erudition);
        Resolver.Resolve(battle, thomas, analyst, [enemy]);
        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, run.Id.Value),
            battle.EmotionalAffinityMatrix);
        var restoredEnemy = restored.Enemies.Single(unit => unit.Id == enemy.Id);
        var restoredThomas = restored.Allies.Single(unit => unit.Id == thomas.Id);
        ThomasTalents.DirectMultiplier(restoredThomas, restoredEnemy, DamageEffectiveness.Neutral).Should().Be(1.05m);
        var normal = Resolver.Resolve(restored, restoredThomas, Strike("Neutral"), [restoredEnemy]);
        normal.LogEntries.Should().NotContain(entry => entry.Type == "WeaknessHit");
        var neutralized = Resolver.Resolve(restored, restoredEnemy, Strike("Rupture"), [restoredThomas]);
        neutralized.LogEntries.Should().NotContain(entry => entry.Type == "WeaknessHit");
    }

    [Fact]
    public async Task ScanUnlocksTheDossierAndCarriesOnlySpeciesKnowledgeToAnotherRun()
    {
        var (run, battle, thomas, _, enemy, _) = Fight(1);
        TacticalCombatRuntimeDto.FromDomain(battle, run: run).Enemies.Should().OnlyContain(entry => !entry.CanInspect);

        var revealed = await Handler(run).Handle(new(run.Id.Value, ThomasTalents.Analyst, enemy.Id.Value, ActorId: thomas.Id.Value), default);
        revealed.Events.First().Impacts.Single(result => result.CombatantId == enemy.Id.Value).AppliedEffects!
            .Should().Contain(entry => entry.Key == ThomasTalents.Analyzed);
        revealed.Combat.Enemies.Single(entry => entry.Combatant.Id == enemy.Id.Value).CanInspect.Should().BeTrue();
        run.KnowsAnalyzedEnemy(enemy.SourceDefinitionKey).Should().BeTrue();

        var (nextRun, nextBattle, nextThomas, _, nextEnemy, other) = Fight(1);
        RunPersistenceMapper.CopyAnalyzedEnemyKnowledge(nextRun, RunPersistenceMapper.ToEntity(run).KnowledgeEntriesJson);
        var snapshot = TacticalCombatRuntimeDto.FromDomain(nextBattle, run: nextRun);
        snapshot.Enemies.Single(entry => entry.Combatant.Id == nextEnemy.Id.Value).CanInspect.Should().BeTrue();
        snapshot.Enemies.Single(entry => entry.Combatant.Id == other.Id.Value).CanInspect.Should().BeFalse();
        snapshot.Allies.Single(entry => entry.Combatant.Id == nextThomas.Id.Value).Level.Should().Be(6);
        ThomasTalents.Effect(nextEnemy, ThomasTalents.Analyzed).Should().BeNull();
        ThomasTalents.DirectMultiplier(nextThomas, nextEnemy, DamageEffectiveness.Neutral).Should().Be(1m);
    }

    [Fact]
    public async Task HallThomasKeepsAPhysicalBasicAttackAndUsesTheStrongerMagicalAnalyst()
    {
        var (run, battle, thomas, _, _, neutralEnemy) = Fight(0, hallDamageStats: true);
        var partyThomas = TacticalCombatRuntimeDto.FromDomain(battle, run: run).Allies
            .Single(entry => entry.Combatant.Id == thomas.Id.Value);
        partyThomas.BasicAttack!.Damage.Should().Be(21);
        partyThomas.BasicAttack.Category.Should().Be("Physical");
        var analyst = Skill(thomas, ThomasTalents.Analyst);
        analyst.BasePower.Should().Be(11);
        analyst.Category.Should().Be("Magic");
        analyst.ManaCost.Should().Be(8);
        var preview = partyThomas.Combatant.Skills.Single(skill => skill.Key == analyst.Key).TargetPreviews!
            .Single(target => target.TargetId == neutralEnemy.Id.Value);
        // 11 power with 13 equipped magic attack against 10 magic defense.
        preview.Amount.Should().Be(15);

        var result = await Handler(run).Handle(new(run.Id.Value, ThomasTalents.Analyst, neutralEnemy.Id.Value,
            ActorId: thomas.Id.Value), default);
        result.Events.First().Impacts.Single(result => result.CombatantId == neutralEnemy.Id.Value).AppliedEffects!
            .Should().Contain(entry => entry.Key == ThomasTalents.Analyzed);
        neutralEnemy.CurrentVitality.Should().Be(neutralEnemy.MaxVitality - preview.Amount);
        thomas.Mana.Should().Be(92);
    }

    [Fact]
    public void ScannedRuptureEnemyLosesItsAdvantageAgainstThomasButKeepsImmunity()
    {
        var (_, battle, thomas, ally, enemy, _) = Fight(1);
        var baseStrike = Strike("Neutral");
        Resolver.Resolve(battle, thomas, Skill(thomas, ThomasTalents.Analyst), [enemy]);
        var empowered = Resolver.Resolve(battle, thomas, baseStrike, [enemy]);
        empowered.LogEntries.Should().Contain(entry => entry.Type == "WeaknessHit" && entry.TargetIds.Contains(enemy.Id.Value));
        ThomasTalents.DirectMultiplier(ally, enemy, DamageEffectiveness.Neutral).Should().Be(1.05m);
        var immune = Resolver.Resolve(battle, thomas, Strike("Deni"), [enemy]);
        immune.LogEntries.Should().Contain(entry => entry.Type == "ImmuneHit");
        var neutralized = Resolver.Resolve(battle, enemy, Strike("Rupture"), [thomas]);
        neutralized.LogEntries.Should().NotContain(entry => entry.Type == "WeaknessHit");
    }

    [Fact]
    public void EruditionRevealsOnlyTheSelectedRankAndDoesNotDamage()
    {
        var (_, battle, thomas, _, enemy, other) = Fight(1);
        var erudition = Skill(thomas, ThomasTalents.Erudition);
        var targets = SideBattleTargeting.ResolveTargets(battle, thomas, erudition, enemy.Id.Value);
        targets.Should().Equal(enemy);
        Resolver.Resolve(battle, thomas, erudition, targets);
        ThomasTalents.Effect(enemy, ThomasTalents.Analyzed).Should().NotBeNull();
        ThomasTalents.Effect(other, ThomasTalents.Analyzed).Should().BeNull();
        enemy.CurrentVitality.Should().Be(enemy.MaxVitality);
    }

    [Fact]
    public async Task LinkOnlyAcceptsAnAnalyzedAllyAndReplaysOneStrikePerManualAttackInEitherDirection()
    {
        var (run, battle, thomas, ally, enemy, _) = Fight(2);
        var analyst = Skill(thomas, ThomasTalents.Analyst);
        var link = Skill(thomas, ThomasTalents.Link);
        SideBattleTargeting.LegalCenters(battle, thomas, analyst).Should().Contain(ally).And.NotContain(thomas);
        SideBattleTargeting.LegalCenters(battle, thomas, link).Should().BeEmpty();
        Resolver.Resolve(battle, thomas, analyst, [ally]);
        SideBattleTargeting.LegalCenters(battle, thomas, link).Should().Equal(ally);
        ThomasTalents.DirectMultiplier(enemy, ally, DamageEffectiveness.Weak).Should().Be(.85m);
        ThomasTalents.DirectMultiplier(enemy, ally, DamageEffectiveness.Resistant).Should().Be(1m);
        Resolver.Resolve(battle, thomas, link, [ally]);

        var handler = Handler(run);
        var fromThomas = await handler.Handle(new(run.Id.Value, TacticalBasicAttack.Key, enemy.Id.Value, ActorId: thomas.Id.Value), default);
        var allyStrike = fromThomas.Events.Where(entry => entry.SkillKey == ThomasTalents.SupportStrike).Should().ContainSingle().Which;
        allyStrike.Automatic.Should().BeTrue();
        allyStrike.ActorId.Should().Be(ally.Id.Value);
        allyStrike.Impacts.Should().Contain(entry => entry.CombatantId == enemy.Id.Value && entry.Effectiveness == "Weak");
        var fromAlly = await handler.Handle(new(run.Id.Value, TacticalBasicAttack.Key, enemy.Id.Value, ActorId: ally.Id.Value), default);
        fromAlly.Events.Where(entry => entry.SkillKey == ThomasTalents.SupportStrike).Should().ContainSingle()
            .Which.ActorId.Should().Be(thomas.Id.Value);
    }

    [Fact]
    public async Task AlterationValidatesTheChoiceAndChangesDefenseAndCastRegisterSeparately()
    {
        var (run, battle, thomas, _, enemy, _) = Fight(2);
        var handler = Handler(run);
        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, ThomasTalents.Alteration, enemy.Id.Value,
            ActorId: thomas.Id.Value, ChosenRegister: "1"), default)).Should().ThrowAsync<ConflictException>();
        thomas.Mana.Should().Be(100);
        var result = await handler.Handle(new(run.Id.Value, ThomasTalents.Alteration, enemy.Id.Value,
            ActorId: thomas.Id.Value, ChosenRegister: "Effroi"), default);
        var profile = Types.Resolve(enemy, battle.EmotionalAffinityMatrix);
        profile.EffectivenessAgainst(EmotionalType.Memoire).Should().Be(DamageEffectiveness.Weak);
        Types.ResolveAttackType(enemy, Strike("Rupture")).Should().Be(EmotionalType.Neutral);
        var snapshot = result.Combat.Enemies.Single(unit => unit.Combatant.Id == enemy.Id.Value).Combatant;
        snapshot.NaturalEmotionalRegister.Should().Be("effroi");
        snapshot.EffectiveAttackRegister.Should().Be("neutral");

        var persisted = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            battle.EmotionalAffinityMatrix);
        var restored = persisted.Enemies.Single(unit => unit.Id == enemy.Id);
        ThomasTalents.EffectiveNaturalType(restored).Should().Be(EmotionalType.Effroi);
        TestTacticalCombatHelper.AdvanceRounds(persisted, 4);
        ThomasTalents.EffectiveNaturalType(restored).Should().Be(EmotionalType.Rupture);
        Types.ResolveAttackType(restored, Strike("Rupture")).Should().Be(EmotionalType.Rupture);
    }

    private static UseTacticalSkillCommandHandler Handler(Run run)
    {
        var repo = new Mock<IRunRepository>();
        repo.Setup(repository => repository.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        var enemy = new Mock<ITacticalEnemyTurnDriver>();
        enemy.Setup(driver => driver.PlayWhileEnemyHasInitiative(It.IsAny<TacticalCombat>())).Returns(new TacticalEnemyTurnsResult([], []));
        return new(repo.Object, Resolver, Mock.Of<ICombatResolutionService>(), Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), enemy.Object);
    }

    private static (Run, TacticalCombat, Combatant, Combatant, Combatant, Combatant) Fight(int branch, bool hallDamageStats = false, IReadOnlyCollection<string>? mixed = null)
    {
        var run = TestGameEngineFactory.CreateRun();
        var thomas = Combatant.Create(CombatantId.New(), "ally.thomas", "Thomas", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 100, 0, ThomasTalents.Skills(mixed ?? Enumerable.Range(1, 5)
                .Select(rank => ThomasTalents.Node(branch, rank)).ToArray()),
            attackPower: hallDamageStats ? 21 : 15, defense: 10, speed: 20, maxMana: 100,
            magicAttack: hallDamageStats ? 13 : 14,
            sourceDefinitionKey: "character.thomas", naturalEmotionalType: EmotionalType.Silence);
        var ally = Combatant.Create(CombatantId.New(), "ally.peer", "Mina", CombatantSide.Player,
            "Fighter", 95, 95, 0, 0, 0, 0, attackPower: 18, speed: 15);
        var enemy = Combatant.CreateEnemy("enemy.rupture", "Adversaire", "Guard", 300, speed: 10,
            naturalEmotionalType: EmotionalType.Rupture);
        var other = Combatant.CreateEnemy("enemy.other", "Autre", "Guard", 250, speed: 8, magicDefense: hallDamageStats ? 10 : 0);
        foreach (var unit in new[] { thomas, ally, enemy }) unit.ApplyEquipmentCombatModifiers(100, 0, 0);
        var room = run.CurrentRoom;
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, room.Nodes.First().Id,
            [(thomas, new(SideBattleRank.Front, 0)), (ally, new(SideBattleRank.Front, 1))],
            [(enemy, new(SideBattleRank.Front, 0)), (other, new(SideBattleRank.Middle, 1))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        run.StartTacticalCombat(battle);
        return (run, battle, thomas, ally, enemy, other);
    }

    private static CombatantSkill Skill(Combatant actor, string key) => actor.Skills.Single(skill => skill.Key == key);
    private static CombatantSkill Strike(string register) => CombatantSkill.Create(
        "skill.test.thomas-strike", "Frappe", "Damage", "SingleEnemy", "Damage", 0, 0, 20, emotionalRegister: register);
}
