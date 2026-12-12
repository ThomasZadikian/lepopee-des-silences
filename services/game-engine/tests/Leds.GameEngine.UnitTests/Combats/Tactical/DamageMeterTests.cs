using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed partial class SideBattleTests
{
    [Fact]
    public void DamageMeterCountsActualHealthAndGuardOnceWithStableSourcesAndHitQuality()
    {
        var hero = Ally("meter.hero", "Mina", "Support", 100, speed: 20);
        var foe = Domain.Combats.Combatant.CreateEnemy("meter.enemy", "Veilleur", "Guard", 100, speed: 5);
        var battle = Make([(hero, Domain.Combats.Tactical.SideBattleRank.Front)], [(foe, Domain.Combats.Tactical.SideBattleRank.Front)]);
        var at = battle.CreatedAtUtc.AddSeconds(12);
        var target = foe.Id.Value;
        var source = hero.Id.Value;
        CombatDamageRecorder.Record(battle,
        [
            TacticalCombatEventDto.Skill(source, "Mina", "stand", "Stand Proud", target,
                [new(target, 8, false, GuardAbsorbed: 4), new(target, 1, true, Critical: true),
                    new(target, 0, false, Missed: true), new(target, 0, false, Dodged: true),
                    new(target, 0, false, Effectiveness: "Immune"), new(target, -3, false),
                    new(target, 99, false, VitalityCapacityOnly: true), new(target, 0, false, GuardAbsorbed: 3, Critical: true)]),
            TacticalCombatEventDto.Tick(target, "Veilleur",
                [new(target, 5, false, PeriodicEffect: new("Bombe", [source, source])),
                    new(target, 2, false, PeriodicEffect: new("Bombe", [source, target]))]),
            TacticalCombatEventDto.Skill(source, "Mina", "stand", "Stand Proud", target,
                [new(source, 3, false)]),
            TacticalCombatEventDto.Skill(source, "Mina", "stand", "Stand Proud", target,
                [new(source, 2, false, DamageCredit: new(target, "reaction.watcher-shield", "Bouclier réflecteur"))]),
        ], at);
        var report = TacticalCombatRuntimeDto.FromDomain(battle).DamageMeter!;
        report.Seconds.Should().Be(12);
        report.Rounds.Should().Be(1);
        report.Partial.Should().BeFalse();
        var stand = report.Entries.Single(entry => entry.SourceId == source && entry.SkillKey == "stand");
        (stand.Normal, stand.Critical, stand.Guard, stand.Hits, stand.CriticalHits, stand.Misses, stand.Dodges, stand.Immunities)
            .Should().Be((8L, 1L, 7L, 3L, 2L, 1L, 1L, 1L));
        var periodic = report.Entries.Single(entry => entry.SourceId == source && entry.Periodic > 0);
        periodic.SkillName.Should().Be("Bombe");
        periodic.Periodic.Should().Be(5);
        report.Entries.Where(entry => entry.Side == "Unattributed").Sum(entry => entry.Normal + entry.Periodic).Should().Be(5);
        var reflection = report.Entries.Single(entry => entry.SkillKey == "reaction.watcher-shield");
        (reflection.SourceId, reflection.Normal, reflection.Side).Should().Be(((Guid?)target, 2L, "Enemy"));
        var reopened = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            battle.EmotionalAffinityMatrix);
        TacticalCombatRuntimeDto.FromDomain(reopened).DamageMeter.Should().BeEquivalentTo(report);
    }

    [Fact]
    public void DamageMeterMarksAnOlderSnapshotPartialAndUsesItsSavedTimeAsBaseline()
    {
        var hero = Ally("meter.hero", "Mina", "Support", 100, speed: 20);
        var foe = Domain.Combats.Combatant.CreateEnemy("meter.enemy", "Veilleur", "Guard", 100, speed: 5);
        var battle = Make([(hero, Domain.Combats.Tactical.SideBattleRank.Front)], [(foe, Domain.Combats.Tactical.SideBattleRank.Front)]);
        var saved = TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value);
        saved.TacticalUsedOnceSkillKeysCsv = "";
        var reopened = TacticalCombatPersistenceMapper.ToDomain(saved, battle.EmotionalAffinityMatrix);
        var initial = TacticalCombatRuntimeDto.FromDomain(reopened).DamageMeter!;
        initial.Partial.Should().BeTrue();
        initial.Seconds.Should().Be(0);
        CombatDamageRecorder.Record(reopened, [], saved.UpdatedAtUtc.AddSeconds(4));
        TacticalCombatRuntimeDto.FromDomain(reopened).DamageMeter!.Seconds.Should().Be(4);
    }
}
