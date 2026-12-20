using FluentAssertions;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing;
using Leds.GameEngine.Application.Combats.EnemyTurns.Bossing.Canon;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.EnemyTurns;

// Fix combat and enemy identities for exact assertions on weighted decisions.
public sealed class SqueletteDeSouvenirsBehaviorsTests
{
    private static CombatantSkill CreateSkill(
        string key, string effectType, string targetingType, int basePower, string category = "Physical")
    {
        return CombatantSkill.Create(
            key, key, effectType, targetingType, effectType, manaCost: 0, chargeCost: 0,
            basePower: basePower, category: category, emotionalRegister: "Neutral");
    }

    [Fact]
    public void SqueletteSouvenir_ShouldCollapse_WhenLowHealth_AndPorteurCendreAlive()
    {
        var griffe = CreateSkill("canon.skill.griffe-dos", "Damage", "SingleEnemy", 10);
        var effondrement = CreateSkill("canon.skill.effondrement", "Damage", "AllEnemies", 6);
        var hero = Combatant.CreateAlly("player.1", "Hero", "Fighter", 100);
        var squelette = Combatant.CreateEnemy("canon.enemy.squelette-souvenir", "Squelette", "Skirmisher", 34, [griffe, effondrement]);
        var porteur = Combatant.CreateEnemy("canon.enemy.porteur-cendre", "Porteur", "Support", 66, []);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [hero], [squelette, porteur]);
        squelette.ApplyDamage(30); // 4/34 HP ~= 12%, under 20%

        var decision = new SqueletteSouvenirBossBehavior().DecideAction(new BossDecisionContext(combat, squelette));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be("canon.skill.effondrement");
        decision.TargetIds.Should().BeEquivalentTo(new[] { hero.Id.Value });
    }

    [Fact]
    public void SqueletteSouvenir_ShouldNotCollapse_WhenLowHealth_ButNoPorteurCendreAllied()
    {
        var griffe = CreateSkill("canon.skill.griffe-dos", "Damage", "SingleEnemy", 10);
        var fragment = CreateSkill("canon.skill.fragment-grave", "Damage", "SingleEnemy", 8, "Magic");
        var etreinte = CreateSkill("canon.skill.etreinte-creuse", "Damage", "SingleEnemy", 6);
        var effondrement = CreateSkill("canon.skill.effondrement", "Damage", "AllEnemies", 6);
        var hero = Combatant.CreateAlly("player.1", "Hero", "Fighter", 100);
        var squelette = Combatant.CreateEnemy(
            "canon.enemy.squelette-souvenir", "Squelette", "Skirmisher", 34, [griffe, fragment, etreinte, effondrement]);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [hero], [squelette]);
        squelette.ApplyDamage(30); // under 20% HP, but alone

        var decision = new SqueletteSouvenirBossBehavior().DecideAction(new BossDecisionContext(combat, squelette));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().BeOneOf("canon.skill.griffe-dos", "canon.skill.fragment-grave", "canon.skill.etreinte-creuse");
    }

    [Fact]
    public void SqueletteSouvenir_ShouldTargetLowestHpPlayer_InTheAttackCycle()
    {
        var griffe = CreateSkill("canon.skill.griffe-dos", "Damage", "SingleEnemy", 10);
        var fragment = CreateSkill("canon.skill.fragment-grave", "Damage", "SingleEnemy", 8, "Magic");
        var etreinte = CreateSkill("canon.skill.etreinte-creuse", "Damage", "SingleEnemy", 6);
        var weak = Combatant.CreateAlly("player.1", "Weak", "Fighter", 100);
        var tough = Combatant.CreateAlly("player.2", "Tough", "Fighter", 100);
        var squelette = Combatant.CreateEnemy(
            "canon.enemy.squelette-souvenir", "Squelette", "Skirmisher", 34, [griffe, fragment, etreinte]);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [weak, tough], [squelette]);
        weak.ApplyDamage(60);

        var decision = new SqueletteSouvenirBossBehavior().DecideAction(new BossDecisionContext(combat, squelette));

        decision.Should().NotBeNull();
        decision!.TargetIds.Should().BeEquivalentTo(new[] { weak.Id.Value });
    }

    [Fact]
    public void PorteurCendre_ShouldHealMostWoundedAlly_WhenBelowFortyPercent()
    {
        var fardeau = CreateSkill("canon.skill.fardeau-partage", "Heal", "SingleAlly", 8, "Magic");
        var hero = Combatant.CreateAlly("player.1", "Hero", "Fighter", 100);
        var porteur = Combatant.CreateEnemy("canon.enemy.porteur-cendre", "Porteur", "Support", 66, [fardeau]);
        var squelette = Combatant.CreateEnemy("canon.enemy.squelette-souvenir", "Squelette", "Skirmisher", 34, []);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [hero], [porteur, squelette]);
        squelette.ApplyDamage(30); // 4/34 HP ~= 12%, under 40%

        var decision = new PorteurCendreBossBehavior().DecideAction(new BossDecisionContext(combat, porteur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be("canon.skill.fardeau-partage");
        decision.TargetIds.Should().BeEquivalentTo(new[] { squelette.Id.Value });
    }

    [Theory]
    [InlineData(2, false, "canon.skill.jet-de-cendre", false)]
    [InlineData(1, false, "canon.skill.sursaut-memoriel", true)]
    [InlineData(1, true, "canon.skill.sursaut-memoriel", false)]
    public void PorteurCendre_Uses_its_seeded_attack_and_does_not_repeat_the_dot_unnecessarily(
        int combatSeed, bool bothAffected, string expectedSkill, bool targetsUnaffected)
    {
        var jet = CreateSkill("canon.skill.jet-de-cendre", "Damage", "SingleEnemy", 9, "Magic");
        var sursaut = CreateSkill("canon.skill.sursaut-memoriel", "Damage", "SingleEnemy", 12, "Magic");
        var weak = Combatant.CreateAlly("player.1", "Weak", "Fighter", 100);
        var tough = Combatant.CreateAlly("player.2", "Tough", "Fighter", 100);
        var porteur = ReplayBoss(2, "canon.enemy.porteur-cendre", "Support", 66, jet, sursaut);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(),
            [weak, tough], [porteur], combatId: ReplayId(combatSeed));
        weak.ApplyDamage(30);
        ApplyDot(weak);
        if (bothAffected) ApplyDot(tough);

        var decision = new PorteurCendreBossBehavior().DecideAction(new BossDecisionContext(combat, porteur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be(expectedSkill);
        decision.TargetIds.Should().Equal((targetsUnaffected ? tough : weak).Id.Value);
    }

    [Fact]
    public void PorteurCendre_Protects_itself_once_after_a_heavy_hit_then_uses_its_remaining_skill()
    {
        var braise = CreateSkill("canon.skill.braise-memorielle", "Guard", "Self", 8, "Magic");
        var jet = CreateSkill("canon.skill.jet-de-cendre", "Damage", "SingleEnemy", 9, "Magic");
        var hero = Combatant.CreateAlly("player.1", "Hero", "Fighter", 100);
        var porteur = ReplayBoss(2, "canon.enemy.porteur-cendre", "Support", 64, braise, jet);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(),
            [hero], [porteur], combatId: ReplayId(1));
        var behavior = new PorteurCendreBossBehavior();
        var context = new BossDecisionContext(combat, porteur);
        // A weakened combat kit without Sursaut still has Jet as its fallback.
        porteur.ApplyDamage(16);
        porteur.RecordDamageTaken(16);

        var reaction = behavior.DecideAction(context);
        reaction.Should().NotBeNull();
        reaction!.SkillKey.Should().Be("canon.skill.braise-memorielle");
        reaction.TargetIds.Should().Equal(porteur.Id.Value);

        var next = behavior.DecideAction(context);
        next.Should().NotBeNull();
        next!.SkillKey.Should().Be("canon.skill.jet-de-cendre");
        next.TargetIds.Should().Equal(hero.Id.Value);
    }

    [Fact]
    public void ChoeurMuet_ShouldFinishSilencedTarget_Regardless()
    {
        var note = CreateSkill("canon.skill.note-tenue", "Damage", "SingleEnemy", 20, "Magic");
        var silenceSkill = CreateSkill("canon.skill.silence", "Debuff", "SingleEnemy", 0, "Magic");
        var silenced = Combatant.CreateAlly("player.1", "Silenced", "Fighter", 100);
        var other = Combatant.CreateAlly("player.2", "Other", "Fighter", 100);
        var choeur = Combatant.CreateEnemy("canon.enemy.choeur-muet", "Chœur", "Disruptor", 74, [note, silenceSkill]);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [silenced, other], [choeur]);
        // Move past the turn-1 "berceuse d'ouverture" opener (80% chance, needs a skill
        // this fixture's boss doesn't own) so the silenced-target priority below is what
        // actually decides the turn, matching this test's "Regardless" intent.
        TestTacticalCombatHelper.AdvanceRounds(combat, 1);

        silenced.ApplyStatusEffect(CombatStatusEffect.Create(
            "canon.skill.silence:Silence", "Silence", StatusEffectKind.Silence, currentTick: 0, durationTicks: 5000));

        var decision = new ChoeurMuetBossBehavior().DecideAction(new BossDecisionContext(combat, choeur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be("canon.skill.note-tenue");
        decision.TargetIds.Should().BeEquivalentTo(new[] { silenced.Id.Value });
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(3, false)]
    public void ChoeurMuet_Opens_with_Berceuse_on_the_party_or_silences_the_fastest_hero(
        int combatSeed, bool lullaby)
    {
        var berceuse = CreateSkill("canon.skill.berceuse-inversee", "Debuff", "AllEnemies", 0, "Magic");
        var silence = CreateSkill("canon.skill.silence", "Debuff", "SingleEnemy", 0, "Magic");
        var slow = Combatant.CreateAlly("player.1", "Slow", "Fighter", 100);
        var fast = Combatant.CreateAlly("player.2", "Fast", "Fighter", 100);
        fast.ApplyStatusEffect(CombatStatusEffect.Create(
            "haste", "Hâte", StatusEffectKind.StatModifier, currentTick: 0, durationTicks: 5000,
            magnitude: 10, stat: CombatStat.Speed));
        var choeur = ReplayBoss(1, "canon.enemy.choeur-muet", "Disruptor", 74, berceuse, silence);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(),
            [slow, fast], [choeur], combatId: ReplayId(combatSeed));

        var decision = new ChoeurMuetBossBehavior().DecideAction(new BossDecisionContext(combat, choeur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be(lullaby ? berceuse.Key : silence.Key);
        decision.TargetIds.Should().BeEquivalentTo(lullaby ? new[] { slow.Id.Value, fast.Id.Value } : new[] { fast.Id.Value });
    }

    [Theory]
    [InlineData(true, false, "canon.skill.note-tenue", true)]
    [InlineData(false, false, "canon.skill.lecture-des-silences", true)]
    [InlineData(true, true, "canon.skill.lecture-des-silences", false)]
    public void ChoeurMuet_Retaliates_against_its_attacker_only_if_the_attacker_still_lives(
        bool hasNote, bool attackerDefeated, string expectedSkill, bool targetAttacker)
    {
        var note = CreateSkill("canon.skill.note-tenue", "Damage", "SingleEnemy", 20, "Magic");
        var lecture = CreateSkill("canon.skill.lecture-des-silences", "Damage", "SingleEnemy", 15, "Magic");
        var wounded = Combatant.CreateAlly("player.1", "Wounded", "Fighter", 100);
        var attacker = Combatant.CreateAlly("player.2", "Attacker", "Fighter", 100);
        var choeur = Combatant.CreateEnemy("canon.enemy.choeur-muet", "Chœur", "Disruptor", 74,
            hasNote ? [note, lecture] : [lecture]);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(),
            [wounded, attacker], [choeur]);
        TestTacticalCombatHelper.AdvanceRounds(combat, 1);
        wounded.ApplyDamage(40);
        choeur.ApplyDamage(20);
        choeur.RecordDamageTaken(20);
        choeur.RecordLastAttacker(attacker.Id.Value);
        if (attackerDefeated) attacker.ApplyDamage(100);

        var decision = new ChoeurMuetBossBehavior().DecideAction(new BossDecisionContext(combat, choeur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be(expectedSkill);
        decision.TargetIds.Should().Equal((targetAttacker ? attacker : wounded).Id.Value);
    }

    [Fact]
    public void ChoeurMuet_ShouldDefaultToLectureDesSilences_AfterFirstTurn_WhenNoOneIsSilenced()
    {
        var lecture = CreateSkill("canon.skill.lecture-des-silences", "Damage", "SingleEnemy", 15, "Magic");
        var hero = Combatant.CreateAlly("player.1", "Hero", "Fighter", 100);
        var choeur = Combatant.CreateEnemy("canon.enemy.choeur-muet", "Chœur", "Disruptor", 74, [lecture]);
        var combat = TestTacticalCombatHelper.Create(RunId.New(), RoomId.New(), NodeId.New(), [hero], [choeur]);
        TestTacticalCombatHelper.AdvanceRounds(combat, 1);

        var decision = new ChoeurMuetBossBehavior().DecideAction(new BossDecisionContext(combat, choeur));

        decision.Should().NotBeNull();
        decision!.SkillKey.Should().Be("canon.skill.lecture-des-silences");
        decision.TargetIds.Should().BeEquivalentTo(new[] { hero.Id.Value });
    }

    private static void ApplyDot(Combatant player) => player.ApplyStatusEffect(CombatStatusEffect.Create(
        "canon.skill.sursaut-memoriel:Burn", "Brûlure", StatusEffectKind.DamageOverTime,
        currentTick: 0, durationTicks: 5000, magnitude: 2, tickInterval: 1400));

    private static CombatId ReplayId(int seed) => new(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, checked((byte)seed)));

    // The enemy id is also part of a replay's deterministic decision seed.
    private static Combatant ReplayBoss(byte seed, string key, string archetype, int hp, params CombatantSkill[] skills)
        => Combatant.Create(
            new CombatantId(new Guid(0x10000000, 0, 0, 0, 0, 0, 0, 0, 0, 0, seed)),
            key, key, CombatantSide.Enemy, archetype, hp, hp, guard: 0, baseGuard: 0, mana: 0, charge: 0,
            skills: skills);
}
