using FluentAssertions;
using Leds.GameEngine.Application.Abstractions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class NarrativeArtContractTests
{
    [Theory]
    [InlineData("porteur", "character.player.self", CombatArts.VeilSkill, 0, 10, false)]
    [InlineData("player.self", "character.player.self", CombatArts.VeilSkill, 0, 10, false)]
    [InlineData("archetype.porteur", "character.player.self", CombatArts.VeilSkill, 0, 10, false)]
    [InlineData("MINA", "character.mina", CombatArts.TelekinesisSkill, 10, 10, false)]
    [InlineData("THOMAS", "character.thomas", CombatArts.AnalyseSkill, 10, 10, false)]
    [InlineData("MANE", "character.mane", CombatArts.SoothingSkill, 35, 7, false)]
    public void ArtRegisterIsOwnedByTheCharacterWithIndependentExplorationAndCombatCosts(
        string alias, string owner, string key, int explorationCost, int battleCost, bool continuous)
    {
        CharacterArts.CanonicalOwner(alias).Should().Be(owner);
        var art = CharacterArts.For(alias).Should().ContainSingle().Which;
        art.CombatSkillKey.Should().Be(key);
        art.ExplorationManaCost.Should().Be(explorationCost);
        art.CombatManaCost.Should().Be(battleCost);
        art.ManaPerSecond.Should().Be(continuous);
        CharacterArts.IsCombatArt(alias, key).Should().BeTrue();
        CharacterArts.IsCombatArt(alias, "skill.other").Should().BeFalse();
        CharacterArts.CanUseInExploration(art, alias, true).Should().BeTrue();
        CharacterArts.CanUseInExploration(art, alias, false).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, battleCost, []).Should().BeTrue();
        CharacterArts.CanUseInCombat(art, alias, false, battleCost, battleCost, []).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost - 1, battleCost, []).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, 0, []).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, battleCost, [], 0).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, battleCost, ["art.used"]).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, battleCost, [art.Key], 2).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, alias, true, battleCost, battleCost, ["art.used"], 2).Should().BeTrue();
        CharacterArts.CanUseInCombat(art with { CombatSkillKey = null }, alias, true, battleCost, battleCost, []).Should().BeFalse();
        CharacterArts.CanUseInExploration(art with { ExplorationActionKey = null }, alias, true).Should().BeFalse();
    }

    [Fact]
    public void ForeignCharacterCannotUseAnArtEvenIfItHasManaOrOneBelongsToAnotherHero()
    {
        var art = CharacterArts.For("mina").Single();
        CharacterArts.For("enemy.forest").Should().BeEmpty();
        CharacterArts.CanAccess("enemy.forest", true).Should().BeFalse();
        CharacterArts.CanUseInCombat(art, "porteur", true, 100, 10, []).Should().BeFalse();
        CharacterArts.CanUseInExploration(art, "porteur", true).Should().BeFalse();
        CombatArts.IsArt(null).Should().BeFalse();
        CharacterArts.IsCombatArtKey("skill.test").Should().BeFalse();
    }

    [Fact]
    public async Task VeilCoversLivingAlliesOnlyAndCorrectlyExpiresInEachRecipientsClock()
    {
        var (run, battle, actor, ally, target, _) = Fight("character.player.self", extraAlly: true);
        var defeated = battle.Allies.Last();
        defeated.ApplyVitalityDamage(defeated.CurrentVitality);
        battle.OnCombatantDefeated(defeated.Id.Value);
        var art = Preview(run, battle, actor);
        art.TargetingType.Should().Be("AllAllies");
        art.LegalTargetIds.Should().BeEquivalentTo([actor.Id.Value, ally.Id.Value]);
        var handler = Handler(run);
        await Reject(handler, run, actor, CombatArts.VeilSkill, target.Id.Value, null);
        await Reject(handler, run, actor, CombatArts.VeilSkill, actor.Id.Value, CombatArts.Advance);
        actor.Mana.Should().Be(100);
        CombatArts.HasUsed(battle, actor).Should().BeFalse();

        var cast = await handler.Handle(new(run.Id.Value, CombatArts.VeilSkill, ally.Id.Value, ActorId: actor.Id.Value), default);
        cast.Events.First().ThreatenedTargetIds.Should().BeEquivalentTo([actor.Id.Value, ally.Id.Value]);
        actor.Mana.Should().Be(90);
        CombatArts.HasUsed(battle, actor).Should().BeTrue();
        CombatArts.HasUsed(battle, ally).Should().BeFalse();
        CombatArts.ReduceIncomingDamage(ally, 100).Should().Be(95);
        CombatArts.ReduceIncomingDamage(ally, 0).Should().Be(0);
        CombatArts.ReduceIncomingDamage(defeated, 100).Should().Be(100);
        defeated.StatusEffects.Should().NotContain(e => e.Key == CombatArts.VeilStatus);

        for (var i = 0; i < 12 && battle.ActiveCombatantId != actor.Id.Value; i++)
            battle.AdvanceToNextCombatant();
        Preview(run, battle, actor).UnavailableReason.Should().Contain("déjà");
        await Reject(handler, run, actor, CombatArts.VeilSkill, null, null);
        TestTacticalCombatHelper.AdvanceRounds(battle, 4);
        actor.StatusEffects.Should().NotContain(e => e.Key == CombatArts.VeilStatus);
        ally.StatusEffects.Should().NotContain(e => e.Key == CombatArts.VeilStatus);
        CombatArts.ReduceIncomingDamage(ally, 100).Should().Be(100);
    }

    [Fact]
    public async Task ArtCannotBeCastBeforeStoryUnlockOrWithoutManaOrAgainstFuneralLaw()
    {
        var (run, battle, actor, ally, enemy, _) = Fight("character.player.self", introduced: false, funeral: true);
        var handler = Handler(run);
        TacticalCombatRuntimeDto.FromDomain(battle).Allies.First().Arts.Should().BeEmpty();
        Preview(run, battle, actor).UnavailableReason.Should().Contain("pas encore accessibles");
        await Reject(handler, run, actor, CombatArts.VeilSkill, null, null);
        run.IntroduceArtsFromStory();
        run.IntroduceArtsFromStory();
        run.ArtsIntroduced.Should().BeTrue();
        Preview(run, battle, ally).UnavailableReason.Should().Contain("n’a plus la main");
        actor.SpendMana(95);
        Preview(run, battle, actor).UnavailableReason.Should().Contain("Mana");
        await Reject(handler, run, actor, CombatArts.VeilSkill, null, null);
        actor.GainMana(100);
        actor.ApplyStatusEffect(Status(battle, actor, "test.stun", StatusEffectKind.Stun));
        Preview(run, battle, actor).UnavailableReason.Should().Contain("ne peut pas utiliser");
        await Reject(handler, run, actor, CombatArts.VeilSkill, null, null);
        actor.DispelOneStatusStack(e => e.Key == "test.stun").Should().BeTrue();
        battle.RegisterCombatantDefeated();
        Preview(run, battle, actor).UnavailableReason.Should().Contain("Éloge Funèbre");
        await Reject(handler, run, actor, CombatArts.VeilSkill, null, null);
        CombatArts.HasUsed(battle, actor).Should().BeFalse();
    }

    [Fact]
    public async Task AnalysisUnlocksTheSpeciesOnceAndNeverUsesTheOrdinaryTalentScan()
    {
        var (run, battle, actor, ally, enemy, other) = Fight("character.thomas");
        run.LearnAnalyzedEnemy(other.SourceDefinitionKey);
        run.LearnAnalyzedEnemy("");
        run.LearnAnalyzedEnemy(other.SourceDefinitionKey);
        run.KnowsAnalyzedEnemy("").Should().BeFalse();
        var art = Preview(run, battle, actor);
        art.DisplayName.Should().Be("Analyse");
        art.LegalTargetIds.Should().BeEquivalentTo([enemy.Id.Value,other.Id.Value]);
        var guardBefore=actor.Guard;
        var handler = Handler(run);
        await Reject(handler, run, actor, CombatArts.AnalyseSkill, ally.Id.Value, null);
        await Reject(handler, run, actor, CombatArts.TelekinesisSkill, enemy.Id.Value, CombatArts.Advance);
        actor.Mana.Should().Be(100);
        var cast = await handler.Handle(new(run.Id.Value, CombatArts.AnalyseSkill, enemy.Id.Value, ActorId: actor.Id.Value), default);
        cast.Events.First().Visual.Should().Be("grimoire");
        run.KnowsAnalyzedEnemy(enemy.SourceDefinitionKey).Should().BeTrue();
        enemy.StatusEffects.Should().NotContain(e => e.Key == ThomasTalents.Analyzed);
        actor.Guard.Should().Be(guardBefore+5);
        cast.Events.First().ThreatenedTargetIds.Should().BeEquivalentTo([enemy.Id.Value,other.Id.Value]);
        enemy.CurrentVitality.Should().Be(enemy.MaxVitality);
        actor.Mana.Should().Be(90);
    }

    [Theory]
    [InlineData(CombatArts.Advance, SideBattleRank.Front)]
    [InlineData(CombatArts.Repel, SideBattleRank.Back)]
    public async Task TelekinesisChoosesExactlyOneLegalAdjacentRank(string direction, SideBattleRank expected)
    {
        var (run, battle, actor, ally, enemy, other) = Fight("character.mina");
        var art = Preview(run, battle, actor);
        art.Directions![enemy.Id.Value].Should().BeEquivalentTo([CombatArts.Advance, CombatArts.Repel]);
        art.Directions[other.Id.Value].Should().Equal(CombatArts.Repel);
        battle.LegalTelekinesisDirections(ally).Should().BeEmpty();
        battle.Telekinesis(ally, direction).Should().BeNull();
        var handler = Handler(run);
        await Reject(handler, run, actor, CombatArts.TelekinesisSkill, enemy.Id.Value, null);
        await Reject(handler, run, actor, CombatArts.TelekinesisSkill, other.Id.Value, CombatArts.Advance);
        await Reject(handler, run, actor, CombatArts.TelekinesisSkill, ally.Id.Value, direction);
        actor.Mana.Should().Be(100);
        var cast = await handler.Handle(new(run.Id.Value, CombatArts.TelekinesisSkill, enemy.Id.Value,
            ActorId: actor.Id.Value, ChosenRegister: direction), default);
        cast.Events.First().RankChanges.Should().ContainSingle();
        battle.RankOf(enemy).Should().Be(expected);
        battle.LegalTelekinesisDirections(enemy).Should().Equal(expected == SideBattleRank.Back ? CombatArts.Advance : CombatArts.Repel);
        actor.Mana.Should().Be(90);
    }

    [Theory]
    [InlineData(StatusEffectKind.DamageOverTime, false)]
    [InlineData(StatusEffectKind.Stun, false)]
    [InlineData(StatusEffectKind.Silence, false)]
    [InlineData(StatusEffectKind.StatModifier, false)]
    [InlineData(StatusEffectKind.Blind, true)]
    public async Task SoothingRemovesOneNegativeEffectAndHealsOnlyWhenAllowed(StatusEffectKind kind, bool blocked)
    {
        var (run, battle, actor, ally, enemy, _) = Fight("character.mane", healingBlocked: blocked);
        ally.ApplyVitalityDamage(50);
        ally.ApplyStatusEffect(Status(battle, ally, CombatArts.VeilStatus, StatusEffectKind.StatModifier,
            CombatStat.IncomingDamageReductionPercent, 5));
        ally.ApplyStatusEffect(Status(battle, ally, "test.buff", StatusEffectKind.StatModifier, CombatStat.AttackPower, 10));
        ally.ApplyStatusEffect(Status(battle, ally, "test.negative", kind, CombatStat.Speed, -10));
        ally.ApplyStatusEffect(Status(battle, ally, "test.second-negative", StatusEffectKind.StatModifier, CombatStat.Defense, -10));
        var art = Preview(run, battle, actor);
        art.TargetingType.Should().Be("SingleAlly");
        art.LegalTargetIds.Should().Equal(ally.Id.Value);
        art.TargetPreviews!.Single().Amount.Should().Be(blocked ? 0 : 5);
        var handler = Handler(run);
        await Reject(handler, run, actor, CombatArts.SoothingSkill, enemy.Id.Value, null);
        await handler.Handle(new(run.Id.Value, CombatArts.SoothingSkill, ally.Id.Value, ActorId: actor.Id.Value), default);
        ally.StatusEffects.Should().NotContain(e => e.Key == "test.negative");
        ally.StatusEffects.Should().Contain(e => e.Key == "test.second-negative");
        ally.StatusEffects.Should().Contain(e => e.Key == CombatArts.VeilStatus);
        ally.StatusEffects.Should().Contain(e => e.Key == "test.buff");
        ally.CurrentVitality.Should().Be(blocked ? 50 : 55);
        actor.Mana.Should().Be(93);
    }

    [Fact]
    public void SoothingCannotTargetTheEnemyOrTheDefeatedAndCapsHealingAtMissingLife()
    {
        var (run, battle, actor, ally, enemy, _) = Fight("character.mane");
        Preview(run, battle, actor).UnavailableReason.Should().Be("Aucune cible valide.");
        ally.ApplyVitalityDamage(2);
        Preview(run, battle, actor).TargetPreviews!.Single().Amount.Should().Be(2);
        CombatArts.Soothe(battle, ally, _ => false);
        ally.CurrentVitality.Should().Be(100);
        CombatArts.Soothe(battle, ally, _ => false);
        Action wrong = () => CombatArts.Soothe(battle, enemy, _ => false);
        wrong.Should().Throw<InvalidOperationException>();
        ally.ApplyVitalityDamage(100);
        Action dead = () => CombatArts.Soothe(battle, ally, _ => false);
        dead.Should().Throw<InvalidOperationException>();
        Preview(run, battle, actor).LegalTargetIds.Should().BeEmpty();
    }

    private static CombatArtRuntimeDto Preview(Run run, TacticalCombat battle, Combatant actor) =>
        TacticalCombatRuntimeDto.FromDomain(battle, run: run).Allies.Single(c => c.Combatant.Id == actor.Id.Value).Arts!.Single();

    private static async Task Reject(UseTacticalSkillCommandHandler handler, Run run, Combatant actor, string key, Guid? target, string? direction)
    {
        await FluentActions.Awaiting(() => handler.Handle(new(run.Id.Value, key, target, ActorId: actor.Id.Value,
            ChosenRegister: direction), default)).Should().ThrowAsync<ConflictException>();
    }

    private static UseTacticalSkillCommandHandler Handler(Run run)
    {
        var repository = new Mock<IRunRepository>();
        repository.Setup(r => r.GetByIdAsync(run.Id, It.IsAny<CancellationToken>())).ReturnsAsync(run);
        var enemy = new Mock<ITacticalEnemyTurnDriver>();
        enemy.Setup(d => d.PlayWhileEnemyHasInitiative(It.IsAny<TacticalCombat>())).Returns(new TacticalEnemyTurnsResult([], []));
        return new(repository.Object, new CombatSkillEffectResolver(), Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), enemy.Object);
    }

    private static CombatStatusEffect Status(TacticalCombat battle, Combatant holder, string key, StatusEffectKind kind,
        CombatStat stat = CombatStat.None, int magnitude = 0) =>
        CombatStatusEffect.Create(key, key, kind, battle.StatusClockFor(holder.Id.Value),
            100 * CombatTime.TicksPerTurn, kind == StatusEffectKind.DamageOverTime ? 1 : magnitude, stat: stat);

    private static (Run, TacticalCombat, Combatant, Combatant, Combatant, Combatant) Fight(string owner,
        bool introduced = true, bool funeral = false, bool healingBlocked = false, bool extraAlly = false)
    {
        var run = TestGameEngineFactory.CreateRun();
        if (introduced) run.IntroduceArtsFromStory();
        var actor = Hero(owner, 50);
        var ally = Hero("character.player.self", 20);
        var enemy = Combatant.CreateEnemy("enemy.forest.a", "A", "Guard", 300, speed: 10);
        var other = Combatant.CreateEnemy("enemy.forest.b", "B", "Guard", 300, speed: 5);
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, run.CurrentRoom.Id, run.CurrentRoom.Nodes.First().Id,
            extraAlly ? [(actor, new(SideBattleRank.Front, 0)), (ally, new(SideBattleRank.Back, 1)), (Hero("character.mina", 15), new(SideBattleRank.Middle, 2))] : [(actor, new(SideBattleRank.Front, 0)), (ally, new(SideBattleRank.Back, 1))],
            [(enemy, new(SideBattleRank.Middle, 0)), (other, new(SideBattleRank.Front, 1))], DateTime.UnixEpoch,
            healingBlocked: healingBlocked, postDeathBasicAttackOnlyEnabled: funeral, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        run.StartTacticalCombat(battle);
        return (run, battle, actor, ally, enemy, other);
    }

    private static Combatant Hero(string key, int speed) =>
        Combatant.Create(CombatantId.New(), key, key, CombatantSide.Player, "Support", 100, 100, 0, 0, 100, 0,
            attackPower: 10, speed: speed, maxMana: 100, sourceDefinitionKey: key);
}
