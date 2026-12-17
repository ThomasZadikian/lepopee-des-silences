using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Combats.Resolution;
using Leds.GameEngine.Application.Rewards.Ports;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.SharedBuildingBlocks.Time;
using Moq;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Common.Exceptions;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    private const string HeroicPorteurNode = "porteur.heroic.1";
    private const string HeroicPorteurCast = "skill.porteur.last-oath";
    private const string HeroicPorteurStrike = "skill.porteur.last-oath.riposte";

    [Fact]
    public void HeroicPointRequiresFiveClassicRingsAndAutomaticallyReceivesFrenzy()
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        string[] rings = ["porteur.rupture.1", "porteur.effroi.3", "porteur.rupture.3",
            "porteur.effroi.2", "porteur.deni.5"];
        var incomplete = () => tree.ValidateSelection([.. rings[..4], HeroicPorteurNode]);
        incomplete.Should().Throw<ConflictException>();
        tree.ValidateSelection([HeroicPorteurNode, tree.Capstone!.Key, .. rings.Reverse()])
            .Should().Equal([.. rings, tree.Capstone.Key, HeroicPorteurNode]);
    }

    [Fact]
    public async Task HeroicOathSurvivesReloadAndCancelsPhysicalRangedToStrikeOnlyTheAttackersRank()
    {
        var tree = HeroTalentTrees.For("character.player.self")!;
        var talents = HeroTalentTrees.CounterGuardFor(tree.Branches[0].Talents.Select(t => t.Key)
            .Append(tree.Capstone!.Key).Append(HeroicPorteurNode));
        var porteur = ModifierTestPorteur();
        var mina = Ally("oath.mina", "Mina", "Support", 700, speed: 5);
        var arrow = ModifierAttack("oath.arrow", 80, "Physical", "ranged");
        var magic = ModifierAttack("oath.magic", 30, "Magic", "ranged");
        var archer = Combatant.CreateEnemy("oath.archer", "Archer", "Guard", 900, [arrow], speed: 15);
        var escort = Combatant.CreateEnemy("oath.escort", "Escorte", "Guard", 900, [arrow], speed: 10);
        var mage = Combatant.CreateEnemy("oath.mage", "Mage", "Guard", 900, [magic], speed: 8);
        archer.ApplyEquipmentCombatModifiers(100, 0, 0);
        mage.ApplyEquipmentCombatModifiers(100, 0, 0);
        var run = TestGameEngineFactory.CreateRun();
        var fight = Make([(porteur, SideBattleRank.Front), (mina, SideBattleRank.Middle)],
            [(archer, SideBattleRank.Back), (escort, SideBattleRank.Back), (mage, SideBattleRank.Middle)], run: run, talents: talents);
        porteur.Skills.Should().Contain(skill => skill.Key == HeroicPorteurCast);
        fight.PorteurTalentProgression.Level.Should().Be(8);
        fight.PorteurTalentProgression.StatBonusPercent.Should().Be(70);
        var resolver = new CombatSkillEffectResolver();
        var command = new UseTacticalSkillCommand(run.Id.Value, HeroicPorteurCast, null, ActorId: porteur.Id.Value);
        var handler = new UseTacticalSkillCommandHandler(RepositoryWith(run), resolver, Mock.Of<ICombatResolutionService>(),
            Mock.Of<IRewardOfferRepository>(), Mock.Of<IClock>(), EmptyDriver());
        var blocked = () => handler.Handle(command, default);
        await blocked.Should().ThrowAsync<ConflictException>().WithMessage("*Frénésie*");
        var restricted = TacticalCombatRuntimeDto.FromDomain(fight).Allies.Single(ally => ally.Combatant.Id == porteur.Id.Value);
        restricted.Combatant.Skills.Single(skill => skill.Key == HeroicPorteurCast).UnavailableReason.Should().Contain("Frénésie");
        fight.ApplyFrenzy(porteur);
        var cast = await handler.Handle(command, default);
        cast.Events.Should().Contain(evt => evt.SkillKey == HeroicPorteurCast && evt.TargetId == porteur.Id.Value);
        var saved = TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value);
        fight = TacticalCombatPersistenceMapper.ToDomain(saved, fight.EmotionalAffinityMatrix);
        porteur = fight.CounterGuardPorteur!;
        mina = fight.Allies.Single(ally => ally != porteur);
        archer = fight.Enemies.Single(enemy => enemy.Id.Value == archer.Id.Value);
        escort = fight.Enemies.Single(enemy => enemy.Id.Value == escort.Id.Value);
        mage = fight.Enemies.Single(enemy => enemy.Id.Value == mage.Id.Value);
        resolver.Resolve(fight, mage, magic, [mina]).AllyRedirects.Should().BeNull();
        fight.CounterGuardProtectorId.Should().Be(porteur.Id.Value);
        var vanilla = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value), fight.EmotionalAffinityMatrix);
        var vanillaStrike = resolver.Resolve(vanilla, vanilla.Enemies.Single(e => e.Id == archer.Id), arrow,
            [vanilla.Allies.Single(ally => ally.Id == mina.Id)]).FollowUpEvents!.Single();
        porteur.ApplyStatusEffect(CombatStatusEffect.Create(TacticalCombat.CounterGuardResolveEffectKey,
            TacticalCombat.CounterGuardResolveName, StatusEffectKind.StatModifier, fight.StatusClockFor(porteur.Id.Value),
            durationTicks: 0, magnitude: 30, stat: CombatStat.None, isPermanent: true));
        var hp = mina.CurrentVitality;
        var porteurHp = porteur.CurrentVitality;
        var result = resolver.Resolve(fight, archer, arrow, [mina]);
        porteur.CurrentVitality.Should().Be(porteurHp);
        mina.CurrentVitality.Should().Be(hp);
        result.AllyRedirects.Should().ContainSingle().Which.IsDamageCancelled.Should().BeTrue();
        result.FollowUpEvents.Should().ContainSingle().Which.SkillKey.Should().Be(HeroicPorteurStrike);
        result.FollowUpEvents![0].Impacts.Where(impact => impact.CombatantId != porteur.Id.Value).Select(impact => impact.CombatantId)
            .Should().BeEquivalentTo([archer.Id.Value, escort.Id.Value]);
        foreach (var hit in result.FollowUpEvents[0].Impacts.Where(impact => impact.CombatantId != porteur.Id.Value))
            ModifierTotal(hit).Should().BeGreaterThan(ModifierTotal(vanillaStrike.Impacts.Single(baseHit => baseHit.CombatantId == hit.CombatantId)));
        fight.CounterGuardResolveMultiplier(porteur).Should().Be(1m);
        fight.CounterGuardProtectorId.Should().BeNull();
        resolver.Resolve(fight, archer, arrow, [mina]).FollowUpEvents.Should().BeNull();
    }
}
