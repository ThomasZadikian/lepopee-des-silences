using FluentAssertions;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.EnemyTurns;

public sealed class BossBehaviorTests
{
    private static CombatantSkill CreateSkill(string key, string effectType, string targetingType, int basePower)
    {
        return CombatantSkill.Create(
            key,
            key,
            effectType,
            targetingType,
            effectType,
            0,
            0,
            basePower, emotionalRegister: "Neutral");
    }

    // Regression test: LowestHpPlayer/HighestHpPlayer used a stable OrderBy, so
    // equal-HP ties always resolved to the first ally (the protagonist). They now
    // break ties with a deterministic per-candidate hash instead.
    [Fact]
    public void GenericBoss_ShouldNotAlwaysTargetTheFirstAlly_WhenAlliesAreTiedAtFullHealth()
    {
        var distinctTargets = new HashSet<Guid>();

        for (var i = 0; i < 20; i++)
        {
            var drain = CreateSkill("test.skill.drain", "Drain", "SingleEnemy", 5);
            var strike = CreateSkill("test.skill.strike", "Damage", "SingleEnemy", 5);
            var ally1 = Combatant.CreateAlly("player.1", "Hero1", "Fighter", 100);
            var ally2 = Combatant.CreateAlly("player.2", "Hero2", "Fighter", 100);
            var boss = Combatant.CreateEnemy("test.enemy.boss", "Test boss", "Boss", 200, [drain, strike]);
            var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally1, ally2], [boss]);

            var decision = new TestBossPolicy().DecideAction(new BossDecisionContext(combat, boss));

            distinctTargets.Add(decision!.TargetIds.Single());
        }

        distinctTargets.Should().HaveCountGreaterThan(1,
            "ties between equally-untouched allies must not always resolve to the same combatant");
    }
    [Fact]
    public void GenericTargetSelectorsRespectHealthStatsAndDefeatedCombatants()
    {
        var weak = Hero("weak", 25, 4, 17, 3);
        var healthy = Hero("healthy", 90, 12, 8, 15);
        var defeated = Hero("defeated", 100, 1, 25, 1);
        var boss = Combatant.CreateEnemy("test.boss", "Boss", "Boss", 200, [CreateSkill("test.attack", "Damage", "SingleEnemy", 5)]);
        var friend = Combatant.CreateEnemy("test.friend", "Friend", "Fighter", 120, mana: 30);
        var friend2 = Combatant.CreateEnemy("test.friend2", "Friend2", "Fighter", 60, mana: 18);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [weak, healthy, defeated], [boss, friend, friend2]);
        defeated.ApplyDamage(100);
        friend.ApplyDamage(30);
        friend2.ApplyDamage(40);
        friend2.SpendMana(13);
        TestBossPolicy.Lowest(combat, boss).Should().BeSameAs(weak);
        TestBossPolicy.Highest(combat, boss).Should().BeSameAs(healthy);
        TestBossPolicy.LeastDefense(combat, boss).Should().BeSameAs(weak);
        TestBossPolicy.LeastMagicDefense(combat, boss).Should().BeSameAs(weak);
        TestBossPolicy.Fastest(combat, boss).Should().BeSameAs(weak);
        TestBossPolicy.Slowest(combat, boss).Should().BeSameAs(healthy);
        TestBossPolicy.Wounded(combat, boss).Should().BeSameAs(friend2);
        TestBossPolicy.Starved(combat, boss, 10).Should().BeSameAs(friend2);
        TestBossPolicy.Starved(combat, boss, 5).Should().BeNull();
        friend.ApplyDamage(120);
        friend2.ApplyDamage(60);
        TestBossPolicy.Wounded(combat, boss).Should().BeNull();
        TestBossPolicy.Starved(combat, boss, 100).Should().BeNull();
    }

    [Fact]
    public void GenericDecisionsNeverCastMissingSkillsOrTargetDefeatedUnits()
    {
        var ally = Hero("alive", 70, 5, 10, 5);
        var fallen = Hero("fallen", 40, 4, 10, 4);
        var boss = Combatant.CreateEnemy("test.boss", "Boss", "Boss", 200, [CreateSkill("test.attack", "Damage", "SingleEnemy", 5)]);
        var companion = Combatant.CreateEnemy("test.friend", "Friend", "Fighter", 100);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [ally, fallen], [boss, companion]);
        fallen.ApplyDamage(100);
        companion.ApplyDamage(100);
        TestBossPolicy.One(boss, "TEST.ATTACK", ally)!.TargetIds.Should().Equal(ally.Id.Value);
        TestBossPolicy.One(boss, "test.missing", ally).Should().BeNull();
        TestBossPolicy.One(boss, "test.attack", null).Should().BeNull();
        TestBossPolicy.Self(boss, "test.attack")!.TargetIds.Should().Equal(boss.Id.Value);
        TestBossPolicy.Self(boss, "test.missing").Should().BeNull();
        TestBossPolicy.AllPlayers(boss, "test.attack", combat)!.TargetIds.Should().Equal(ally.Id.Value);
        TestBossPolicy.AllPlayers(boss, "test.missing", combat).Should().BeNull();
        TestBossPolicy.AllEnemies(boss, "test.attack", combat)!.TargetIds.Should().Equal(boss.Id.Value);
        TestBossPolicy.AllEnemies(boss, "test.missing", combat).Should().BeNull();
        ally.ApplyDamage(100);
        TestBossPolicy.AllPlayers(boss, "test.attack", combat).Should().BeNull();
        TestBossPolicy.Highest(combat, boss).Should().BeNull();
        boss.ApplyDamage(200);
        TestBossPolicy.AllEnemies(boss, "test.attack", combat).Should().BeNull();
    }

    [Fact]
    public void GenericStatusSelectorsDistinguishBuffDebuffAndPeriodicDamage()
    {
        var afflicted = Hero("afflicted", 70, 5, 10, 5);
        var healthy = Hero("healthy", 100, 4, 10, 4);
        var boss = Combatant.CreateEnemy("test.boss", "Boss", "Boss", 200);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [afflicted, healthy], [boss]);
        var poison = CombatStatusEffect.Create("test.poison", "Poison", StatusEffectKind.DamageOverTime, 0, 5, magnitude: 7, tickInterval: 1);
        var slow = CombatStatusEffect.Create("test.slow", "Slow", StatusEffectKind.StatModifier, 0, 5, magnitude: -3, stat: CombatStat.Speed);
        var guard = CombatStatusEffect.Create("test.guard", "Guard", StatusEffectKind.StatModifier, 0, 5, magnitude: 4, stat: CombatStat.Defense);
        afflicted.ApplyStatusEffect(poison);
        afflicted.ApplyStatusEffect(slow);
        healthy.ApplyStatusEffect(guard);
        TestBossPolicy.Negative(afflicted, CombatStat.Speed).Should().BeTrue();
        TestBossPolicy.Negative(healthy, CombatStat.Defense).Should().BeFalse();
        TestBossPolicy.Negative(afflicted, CombatStat.Defense).Should().BeFalse();
        TestBossPolicy.Positive(afflicted).Should().BeFalse();
        TestBossPolicy.Positive(healthy).Should().BeTrue();
        TestBossPolicy.Status(combat, "TEST.POISON").Should().BeSameAs(afflicted);
        TestBossPolicy.Status(combat, "test.missing").Should().BeNull();
        TestBossPolicy.WithoutDot(combat, boss).Should().BeSameAs(healthy);
        healthy.ApplyStatusEffect(poison);
        TestBossPolicy.WithoutDot(combat, boss).Should().BeNull();
        afflicted.ApplyDamage(100);
        TestBossPolicy.Status(combat, "test.slow").Should().BeNull();
    }

    [Fact]
    public void GenericBossReactionsAreDeterministicAndPowerfulHitIsConsumedOnce()
    {
        var attacker = Hero("attacker", 100, 5, 10, 5);
        var boss = Combatant.CreateEnemy("test.boss", "Boss", "Boss", 200);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [attacker], [boss]);
        TestBossPolicy.Attacker(combat, boss).Should().BeNull();
        boss.RecordLastAttacker(attacker.Id.Value);
        TestBossPolicy.Attacker(combat, boss).Should().BeSameAs(attacker);
        boss.RecordDamageTaken(49);
        TestBossPolicy.PowerfulHit(boss).Should().BeFalse();
        boss.RecordDamageTaken(50);
        TestBossPolicy.PowerfulHit(boss).Should().BeTrue();
        TestBossPolicy.PowerfulHit(boss).Should().BeFalse();
        TestBossPolicy.Roll(combat, boss, 0).Should().BeFalse();
        TestBossPolicy.Roll(combat, boss, 1).Should().BeTrue();
        TestBossPolicy.Roll(combat, boss, .5).Should().Be(TestBossPolicy.Roll(combat, boss, .5));
        attacker.ApplyDamage(100);
        TestBossPolicy.Attacker(combat, boss).Should().BeNull();
    }

    private static Combatant Hero(string key, int hp, int defense, int speed, int magicDefense)
        => Combatant.Create(CombatantId.New(), key, key, CombatantSide.Player, "Fighter", 100, hp,
            0, 0, 20, 0, defense: defense, speed: speed, maxMana: 20, magicDefense: magicDefense);

    private sealed class TestBossPolicy : ScriptedBossBehaviorBase
    {
        internal static Combatant? Lowest(ICombatContext c, Combatant b) => LowestHpPlayer(c,b);
        internal static Combatant? Highest(ICombatContext c, Combatant b) => HighestHpPlayer(c,b);
        internal static Combatant? LeastDefense(ICombatContext c, Combatant b) => LeastDefendedPlayer(c,b);
        internal static Combatant? LeastMagicDefense(ICombatContext c, Combatant b) => LowestMagicDefensePlayer(c,b);
        internal static Combatant? Fastest(ICombatContext c, Combatant b) => FastestPlayer(c,b);
        internal static Combatant? Slowest(ICombatContext c, Combatant b) => SlowestPlayer(c,b);
        internal static Combatant? Wounded(ICombatContext c, Combatant b) => MostWoundedAlly(c,b);
        internal static Combatant? Starved(ICombatContext c, Combatant b,int x) => MostManaStarvedAlly(c,b,x);
        internal static BossActionDecision? One(Combatant b,string s,Combatant? t) => Strike(b,s,t);
        internal static BossActionDecision? Self(Combatant b,string s) => OnSelf(b,s);
        internal static BossActionDecision? AllPlayers(Combatant b,string s,ICombatContext c) => OnAllPlayers(b,s,c);
        internal static BossActionDecision? AllEnemies(Combatant b,string s,ICombatContext c) => OnAllAllies(b,s,c);
        internal static bool Negative(Combatant c,CombatStat s) => HasNegativeStatModifier(c,s);
        internal static bool Positive(Combatant c) => HasAnyPositiveStatModifier(c);
        internal static Combatant? Status(ICombatContext c,string s) => PlayerWithStatus(c,s);
        internal static Combatant? WithoutDot(ICombatContext c,Combatant b) => PlayerWithoutDot(c,b);
        internal static bool PowerfulHit(Combatant c) => TookPowerfulHit(c);
        internal static Combatant? Attacker(ICombatContext c,Combatant b) => LastAttacker(c,b);
        internal static bool Roll(ICombatContext c,Combatant b,double p) => Chance(c,b,"test",p);
        public override string BossKey => "test.enemy.boss";
        public override BossActionDecision? DecideAction(BossDecisionContext context)
            => Strike(context.Boss, "test.skill.drain", HighestHpPlayer(context.Combat, context.Boss));
    }
}
