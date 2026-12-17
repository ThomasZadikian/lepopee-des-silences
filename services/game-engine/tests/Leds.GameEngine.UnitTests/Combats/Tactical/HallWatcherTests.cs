using Leds.GameEngine.Domain.Combats.StatusEffects;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Combats.EncounterComposition;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Infrastructure.Combats.EncounterComposition;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class HallWatcherTests
{
    [Fact]
    public void VeilOfVigilanceSharesActualHealthLossAndLeavesAnInheritanceOnDeath()
    {
        var (fight, hero, watcher, escort, room) = Battle("Vigie", 5);
        var resolver = new CombatSkillEffectResolver();
        escort.ApplyVitalityDamage(20);
        resolver.Resolve(fight, watcher, Skill(TacticalCombat.WatcherWard, "WatcherWard", "SingleAlly"), [escort]);
        escort.CurrentVitality.Should().Be(190); // 180 + 5% of 200
        fight.WatcherProtector(escort).Should().Be(watcher);
        fight.WatcherSharedAmount(watcher, 40).Should().Be(10);

        resolver.Resolve(fight, watcher, Skill(TacticalCombat.WatcherVigil, "WatcherVigil", "Self"), [watcher]);
        fight.WatcherSharedAmount(watcher, 40).Should().Be(20);
        TacticalCombat.WatcherIncomingMultiplier(watcher).Should().Be(1.50m);
        room.HallSconcesExtinguished.Should().BeFalse();
        var action = Land(fight, hero, Skill("skill.fixture.hit", "Damage", "SingleEnemy", 40), escort);
        action.HallSconcesExtinguishedBy.Should().Be(watcher.Id.Value);
        action.LogEntries.Should().Contain(entry => entry.Type == "WatcherProtection");
        watcher.CurrentVitality.Should().BeLessThan(watcher.MaxVitality);
        room.HallSconcesExtinguished.Should().BeTrue();
        var next = Land(fight, hero, Skill("skill.fixture.hit", "Damage", "SingleEnemy", 20), escort);
        next.HallSconcesExtinguishedBy.Should().BeNull();
        watcher.ApplyVitalityDamage(watcher.CurrentVitality);
        fight.OnCombatantDefeated(watcher.Id.Value);
        fight.WatcherProtector(escort).Should().BeNull();
        TacticalCombat.WatcherIncomingMultiplier(escort).Should().Be(.85m);
    }

    [Fact]
    public void InquisitionRefreshesConvertsAndTransfersAfterRehydration()
    {
        var (fight, hero, watcher, escort, _) = Battle("Inquisition", 5);
        var attack = Skill(TacticalCombat.WatcherInquisition, "Damage", "SingleEnemy", 8);
        Land(fight, watcher, attack, hero);
        var first = TacticalCombat.WatcherStatus(hero, TacticalCombat.WatcherMark)!;
        first.Magnitude.Should().Be(3);
        fight.AdvanceToNextCombatant();
        Land(fight, watcher, attack, hero);
        TacticalCombat.WatcherStatus(hero, TacticalCombat.WatcherMark)!.Magnitude.Should().Be(6);
        Land(fight, watcher, attack, hero);
        TacticalCombat.WatcherStatus(hero, TacticalCombat.WatcherMark).Should().BeNull();
        TacticalCombat.WatcherIncomingMultiplier(hero).Should().Be(1.05m);

        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(fight, fight.RunId.Value),
            fight.EmotionalAffinityMatrix);
        var victim = restored.Allies.Single(u => u.Id == hero.Id);
        var enemy = restored.Enemies.Single(TacticalCombat.IsHallWatcher);
        TacticalCombat.WatcherIncomingMultiplier(victim).Should().Be(1.05m);
        victim.ApplyVitalityDamage(victim.CurrentVitality - 1);
        Land(restored, enemy, attack, victim);
        var replacement = restored.Allies.Single(u => u.Id != hero.Id);
        Land(restored, enemy, attack, replacement);
        TacticalCombat.WatcherStatus(replacement, TacticalCombat.WatcherSentence)!.Magnitude.Should().Be(5);
        TacticalCombat.WatcherStatus(replacement, TacticalCombat.WatcherMark)!.Magnitude.Should().Be(3);
        escort.IsDefeated.Should().BeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DirectAndSharedPeriodicDamageIdentifyTheSconceImpact(bool throughAlly)
    {
        var (fight, _, watcher, escort, room) = Battle("Vigie", 3);
        new CombatSkillEffectResolver().Resolve(fight, watcher,
            Skill(TacticalCombat.WatcherWard, "WatcherWard", "SingleAlly"), [escort]);
        var holder = throughAlly ? escort : watcher;
        var turn = CombatTime.TicksPerTurn;
        holder.ApplyStatusEffect(CombatStatusEffect.Create("test.fire", "Braise", StatusEffectKind.DamageOverTime,
            fight.StatusClockFor(holder.Id.Value), turn * 3, magnitude: 25, tickInterval: turn));
        room.HallSconcesExtinguished.Should().BeFalse();
        for (var i = 0; i < 4 && !room.HallSconcesExtinguished; i++)
            fight.AdvanceToNextCombatant();
        room.HallSconcesExtinguished.Should().BeTrue();
        var evt = TacticalImpactRecorder.BuildTickEvents(fight).Should()
            .ContainSingle(action => action.HallSconcesExtinguishedBy.HasValue).Which;
        evt.HallSconcesExtinguishedBy.Should().Be(watcher.Id.Value);
        evt.Impacts.Should().Contain(impact => impact.CombatantId == watcher.Id.Value && (impact.VitalityDelta > 0 || impact.GuardAbsorbed > 0));
    }

    [Fact]
    public void ClairvoyancePullsAndMakesOnlyMarkedAttackersGetStrongerReflection()
    {
        var (fight, hero, watcher, escort, _) = Battle("Clairvoyance", 5);
        var resolver = new CombatSkillEffectResolver();
        var pull = resolver.Resolve(fight, watcher, Skill(TacticalCombat.WatcherSight, "WatcherSight", "SingleEnemy"), [hero])
            .FollowUpEvents.Should().ContainSingle().Which;
        pull.Kind.Should().Be("Move");
        pull.ActorId.Should().Be(hero.Id.Value);
        pull.WatcherPullSourceId.Should().Be(watcher.Id.Value);
        pull.PreviousRank.Should().NotBe(pull.Rank);
        resolver.Resolve(fight, watcher, Skill(TacticalCombat.WatcherSight, "WatcherSight", "SingleEnemy"), [hero])
            .FollowUpEvents.Should().BeNullOrEmpty();
        fight.RankOf(hero).Should().Be(SideBattleRank.Front);
        TacticalCombat.WatcherIncomingMultiplier(hero).Should().Be(1.04m);
        hero.EffectiveSpeed.Should().Be(18);
        resolver.Resolve(fight, watcher, Skill(TacticalCombat.WatcherWard, "WatcherWard", "SingleAlly"), [escort]);
        var old = hero.CurrentVitality;
        var enemyOld = escort.CurrentVitality;
        Combatant[] observed = [hero, watcher, escort];
        var before = TacticalImpactRecorder.Capture(observed, true, fight);
        var attack = Land(fight, hero, Skill("skill.fixture.hit", "Damage", "SingleEnemy", 40), escort);
        var impacts = TacticalImpactRecorder.Diff(before, observed, attack.LogEntries, fight);
        impacts.Single(impact => impact.CombatantId == hero.Id.Value).ReflectionCues.Should()
            .Equal(new TacticalReflectionCueDto("watcher", "return", escort.Id.Value));
        impacts.Single(impact => impact.CombatantId == escort.Id.Value).ReflectionCues.Should()
            .Equal(new TacticalReflectionCueDto("watcher", "shield", hero.Id.Value));
        impacts.Where(impact => impact.CombatantId == watcher.Id.Value).Should().OnlyContain(impact => impact.ReflectionCues == null);
        var netDamage = enemyOld - escort.CurrentVitality;
        (old - hero.CurrentVitality).Should().Be(TacticalCombat.WatcherPercent(netDamage + 2, 15));
        TacticalCombat.WatcherStatus(escort, TacticalCombat.WatcherMirror).Should().BeNull();
    }

    [Fact]
    public void LanternDrawAndProgressionNeverIgnoreTheHeroCap()
    {
        var profile = HallWatcherProfile.Create();
        var skills = profile.Branches.SelectMany(b => b.Ranks.Append(b.Final)).Prepend(profile.Innate!)
            .SelectMany(t => t.Grant ?? []).Distinct().ToArray();
        var profiles = new CampaignEnemyProfiles([profile]);
        var first = profiles.Select(profile.EnemyKey, skills, 3, "hall", Guid.Empty, Guid.Empty, 0, heroLevel: 1)!;
        first.Talents.Progression.Level.Should().BeInRange(1, 2);
        first.SkillKeys.Should().NotContain(TacticalCombat.WatcherLantern);
        Enumerable.Range(0, 100).Select(slot => profiles.Select(profile.EnemyKey, skills, 3, "hall", Guid.Empty, Guid.Empty, slot, 6)!)
            .Where(mount => mount.Talents.FinalUnlocked).Should().NotBeEmpty().And
            .OnlyContain(mount => mount.SkillKeys.Length == 3 && mount.SkillKeys.Contains(TacticalCombat.WatcherLantern));
    }

    [Fact]
    public void HallWatcherNeverAppearsAloneOrWithAnotherWatcher()
    {
        var watcher = Catalog(TacticalCombat.WatcherKey, ["unique-escort"]);
        var escort = Catalog("enemy.hall-escort.fixture", []);
        for (var index = 0; index < 60; index++)
        {
            var encounter = new EncounterCompositionPolicy().Compose(new EncounterCompositionContext(
                "Threshold", 0, 3, "Combat", [watcher, escort], RoomKey: Room.HallCatalogKey,
                InfiniteWayRoll: new(index.ToString(), Guid.Empty, Guid.Empty)));
            var count = encounter.SelectedEnemies.Count(e => e.Key == TacticalCombat.WatcherKey);
            count.Should().BeLessThanOrEqualTo(1);
            if (count != 0)
                encounter.SelectedEnemies.Count.Should().BeInRange(2, 3);
        }
    }

    private static CatalogEnemyDefinition Catalog(string key, string[] tags) => new(
        key, key, "", "Guard", ["Threshold"], 1, 1, 5, tags, [], 0, Registre: "Deni", BoundRoomKeys: [Room.HallCatalogKey]);

    private static (TacticalCombat Fight, Combatant Hero, Combatant Watcher, Combatant Escort, Room Room) Battle(string branch, int rank)
    {
        var run = TestGameEngineFactory.CreateRun();
        var room = run.CurrentRoom;
        room.AttachCatalogBinding(new CatalogRoomBinding(Room.HallCatalogKey, "Hall", null, null, null, null, null, true));
        var hero = Combatant.Create(CombatantId.New(), "player.self", "Porteur", CombatantSide.Player,
            "Protagonist", 500, 500, 0, 0, 0, 0, attackPower: 12, defense: 8, speed: 20);
        var ally = Combatant.Create(CombatantId.New(), "test.ally", "Mina", CombatantSide.Player,
            "Support", 500, 500, 0, 0, 0, 0, attackPower: 12, defense: 8, speed: 5);
        var watcher = Combatant.CreateEnemy(TacticalCombat.WatcherKey, "Le Veilleur", "Guard", 300,
            attackPower: 12, speed: 12, mana: 100,
            talentLoadout: new(5, rank, false, branch, SideBattleRank.Front, []));
        var escort = Combatant.CreateEnemy("test.escort", "Escort", "Guard", 200, defense: 10, speed: 4);
        var fight = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, room.Nodes.First().Id,
            [(hero, new(SideBattleRank.Back, 0)), (ally, new(SideBattleRank.Middle, 1))],
            [(watcher, new(SideBattleRank.Front, 0)), (escort, new(SideBattleRank.Front, 1))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        fight.BindHallSconces(room);
        return (fight, hero, watcher, escort, room);
    }

    private static CombatSkillEffectResolution Land(TacticalCombat fight, Combatant source, CombatantSkill skill, Combatant target)
    {
        // Hit rolls are deterministic. Bump the combat hit seed on a miss, retaining the actual skill key and effect.
        var resolver = new CombatSkillEffectResolver();
        for (var attempt = 0; attempt < 40; attempt++)
        {
            var result = resolver.Resolve(fight, source, skill, [target]);
            if (result.LogEntries.All(entry => entry.Type != "AttackMissed")) return result;
            fight.AdvanceToNextCombatant();
        }
        throw new InvalidOperationException("The scripted fixture did not land an attack.");
    }

    private static CombatantSkill Skill(string key, string method, string target, int power = 0) =>
        CombatantSkill.Create(key, key, "Damage", target, method, 0, 0, power, emotionalRegister: "Neutral");
}
