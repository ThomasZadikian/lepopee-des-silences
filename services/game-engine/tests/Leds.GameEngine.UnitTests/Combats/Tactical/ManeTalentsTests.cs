using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class ManeTalentsTests
{
    [Theory]
    [InlineData(1, 30, 1.15)]
    [InlineData(3, 16, 1.10)]
    public void MixedCompassionCombinesItsCostsAndPotency(int firstBranch, int heal, double damage)
    {
        var skills = ManeTalents.Skills([
            ManeTalents.Node(firstBranch, 1), ManeTalents.Node(1, 2), ManeTalents.Node(2, 3),
            ManeTalents.Node(2, 4), ManeTalents.Node(2, 5), ManeTalents.Final
        ]);
        skills.Select(skill => skill.Key).Should().Equal(
            ManeTalents.Compassion, ManeTalents.Pity, ManeTalents.Judgement);
        var innate = skills.Single(skill => skill.Key == ManeTalents.Compassion);
        innate.ManaCost.Should().Be(20);
        ManeTalents.CompassionHealingPercent(innate).Should().Be(heal);
        ManeTalents.CompassionAttackMultiplier(innate).Should().Be((decimal)damage);
        ManeTalents.Description(innate).Should().Contain($"{heal} %").And.Contain("soin calculé");
    }

    [Fact]
    public void LoadoutOnlyGrantsRankFourTechniqueAndFinalWhenPathIsComplete()
    {
        ManeTalents.Skills([ManeTalents.Node(1, 2), ManeTalents.Final]).Select(skill => skill.Key)
            .Should().Equal(ManeTalents.Compassion);
        ManeTalents.Skills(Path(1, 3)).Select(skill => skill.Key).Should().Equal(ManeTalents.Compassion);
        ManeTalents.Skills(Path(1, 4)).Select(skill => skill.Key).Should().Equal(ManeTalents.Compassion, ManeTalents.Vengeance);
        ManeTalents.Skills([.. Path(2, 5), ManeTalents.Final]).Select(skill => skill.Key)
            .Should().Equal(ManeTalents.Compassion, ManeTalents.Pity, ManeTalents.Judgement);
    }

    [Fact]
    public void CompassionHealsAndArmedVengeanceUsesNextHealingTickAfterReload()
    {
        var (battle, mane, ally, enemy, _) = Fight(1);
        var resolver = new CombatSkillEffectResolver();
        var compassion = Skill(mane, ManeTalents.Compassion);
        var vengeance = Skill(mane, ManeTalents.Vengeance);
        ally.ApplyVitalityDamage(50);
        ally.SpendMana(50);

        SideBattleTargeting.LegalCenters(battle, mane, compassion).Should().Contain(ally).And.Contain(enemy);
        resolver.Resolve(battle, mane, compassion, [ally]);
        ally.CurrentVitality.Should().Be(58);
        mane.Mana.Should().Be(83);
        ally.Mana.Should().Be(50, "the current cast does not count as a pre-existing HoT");
        resolver.Resolve(battle, mane, compassion, [ally]);
        ally.Mana.Should().Be(60);
        resolver.Resolve(battle, mane, vengeance, [mane]);
        mane.Mana.Should().Be(48);

        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            battle.EmotionalAffinityMatrix);
        var restoredAlly = restored.Allies.Single(unit => unit.Id == ally.Id);
        var restoredEnemy = restored.Enemies.Single(unit => unit.Id == enemy.Id);
        var before = restoredEnemy.CurrentVitality;
        resolver.Resolve(restored, restoredEnemy, TacticalBasicAttack.Descriptor, [restoredAlly]);
        (before - restoredEnemy.CurrentVitality).Should().Be(2, "the next regeneration tick is 1 base PV plus 1 remainder PV");
        var wound = ManeTalents.Effect(restoredEnemy, ManeTalents.VengeanceWound)!;
        wound.IsMagnitudePercentOfMax.Should().BeTrue();
        wound.Magnitude.Should().Be(1);
        (wound.ExpiresAtTick - restored.StatusClockFor(restoredEnemy.Id.Value)).Should().Be(5 * CombatTime.TicksPerTurn);
        var hot = restoredAlly.StatusEffects.Where(effect => effect.Kind == StatusEffectKind.HealOverTime).ToArray();
        hot.Sum(effect => effect.ConsumeDueTicks(restored.StatusClockFor(restoredAlly.Id.Value) + 5 * CombatTime.TicksPerTurn))
            .Should().Be(9);
    }

    [Fact]
    public void CompassionSplashesOnlyItsRankAndUsesActualVitalityLossForBurn()
    {
        var (battle, mane, _, enemy, other) = Fight(2);
        var compassion = Skill(mane, ManeTalents.Compassion);
        SideBattleTargeting.ResolveTargets(battle, mane, compassion, enemy.Id.Value).Should().Equal(enemy, other);
        var initial = enemy.CurrentVitality;
        var secondaryInitial = other.CurrentVitality;
        Landed(battle, mane, compassion, enemy);
        var direct = initial - enemy.CurrentVitality;
        var splash = secondaryInitial - other.CurrentVitality;
        direct.Should().BeGreaterThan(0);
        splash.Should().Be(ManeTalents.Percent(direct, 25));
        ManeTalents.Effect(enemy, ManeTalents.CompassionBurn)!.Magnitude.Should().Be(Math.Max(1, ManeTalents.Percent(direct, 10)));
        ManeTalents.Effect(other, ManeTalents.CompassionBurn)!.Magnitude.Should().Be(Math.Max(1, ManeTalents.Percent(splash, 10)));
    }

    [Fact]
    public void PityUsesLowestAbsoluteVitalityAndRecoversManaOnlyOnOwnKill()
    {
        var (battle, mane, ally, enemy, other) = Fight(2);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality - 1);
        ally.ApplyVitalityDamage(30);
        var pity = Skill(mane, ManeTalents.Pity);
        SideBattleTargeting.LegalCenters(battle, mane, pity).Should().Equal(enemy);
        SideBattleTargeting.ResolveTargets(battle, mane, pity, other.Id.Value).Should().BeEmpty();

        var manaDuringAttempt = Landed(battle, mane, pity, enemy, manaBeforeCast: 50);
        enemy.IsDefeated.Should().BeTrue();
        other.IsDefeated.Should().BeFalse();
        (mane.Mana - manaDuringAttempt).Should().Be(5, "Pitié costs 20 before the 25-mana KO refund");
        ally.CurrentVitality.Should().BeInRange(64, 65);
    }

    [Fact]
    public void PityDoesNotRefundManaOrHealWhenTheTargetSurvives()
    {
        var (battle, mane, ally, _, weakest) = Fight(2);
        ally.ApplyVitalityDamage(30);
        Landed(battle, mane, Skill(mane, ManeTalents.Pity), weakest, manaBeforeCast: 50);
        weakest.IsDefeated.Should().BeFalse();
        mane.Mana.Should().Be(30);
        ally.CurrentVitality.Should().Be(60);
    }

    [Fact]
    public void BothProtectionsReducePeriodicDamageDuringTheOwnersActivation()
    {
        var (battle, mane, ally, enemy, _) = Fight(3);
        var resolver = new CombatSkillEffectResolver();
        var compassion = Skill(mane, ManeTalents.Compassion);
        resolver.Resolve(battle, mane, compassion, [ally]);
        resolver.Resolve(battle, mane, Skill(mane, ManeTalents.BrotherlyLove), [ally]);
        ManeTalents.ApplyStatus(battle, ally, enemy, compassion, "test.mane.incoming-dot", "Dégâts de test",
            StatusEffectKind.DamageOverTime, 20, 1);

        battle.AdvanceToNextCombatant();

        battle.ActiveCombatantId.Should().Be(ally.Id.Value);
        ally.CurrentVitality.Should().Be(73, "the protections multiply: round(20 × .95 × .90) = 17");
    }

    [Fact]
    public void GroupPathAffectsLivingAlliesAndActivatesFocusWithBothProtections()
    {
        var (battle, mane, ally, enemy, _) = Fight(3);
        var resolver = new CombatSkillEffectResolver();
        var love = Skill(mane, ManeTalents.BrotherlyLove);
        var compassion = Skill(mane, ManeTalents.Compassion);
        ally.ApplyVitalityDamage(50);
        mane.ApplyVitalityDamage(50);
        ally.SpendMana(30);

        resolver.Resolve(battle, mane, love, [ally]);
        ManeTalents.Effect(ally, ManeTalents.JoinedFocus).Should().BeNull();
        var targets = SideBattleTargeting.ResolveTargets(battle, mane, compassion, ally.Id.Value);
        targets.Should().Equal(ally, mane);
        SideBattleTargeting.ResolveTargets(battle, mane, compassion, enemy.Id.Value).Should().Equal(enemy);
        resolver.Resolve(battle, mane, compassion, targets);
        ally.CurrentVitality.Should().Be(71);
        mane.CurrentVitality.Should().Be(60);
        ally.Mana.Should().Be(72);
        mane.Mana.Should().Be(59);
        ally.EffectiveFocus.Should().Be(25);
        ManeTalents.IncomingDamageMultiplier(ally).Should().Be(.855m);
        ManeTalents.DirectDamageMultiplier(ally, enemy).Should().Be(1.10m);
        ManeTalents.Effect(ally, ManeTalents.JoinedFocus)!.ExpiresAtTick.Should().Be(
            battle.StatusClockFor(ally.Id.Value) + 3 * CombatTime.TicksPerTurn + 1);
    }

    [Fact]
    public void JudgementRestoresBothResourcesWithoutAnEnemyTargetSelection()
    {
        var (battle, mane, ally, enemy, _) = Fight(3, final: true);
        var judgement = Skill(mane, ManeTalents.Judgement);
        mane.ApplyVitalityDamage(50);
        ally.ApplyVitalityDamage(50);
        mane.SpendMana(50);
        ally.SpendMana(50);

        SideBattleTargeting.LegalCenters(battle, mane, judgement).Should().Equal(mane);
        var targets = SideBattleTargeting.ResolveTargets(battle, mane, judgement, mane.Id.Value);
        targets.Should().Contain(ally).And.Contain(enemy);
        new CombatSkillEffectResolver().Resolve(battle, mane, judgement, targets);
        mane.Mana.Should().Be(50);
        mane.CurrentVitality.Should().Be(75);
        ally.Mana.Should().Be(75);
        ally.CurrentVitality.Should().Be(62);
    }

    private static int Landed(TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant target,
        int manaBeforeCast = 100)
    {
        var resolver = new CombatSkillEffectResolver();
        for (var attempt = 0; attempt < 30; attempt++)
        {
            if (actor.Mana < manaBeforeCast) actor.GainMana(manaBeforeCast - actor.Mana);
            if (actor.Mana > manaBeforeCast) actor.SpendMana(actor.Mana - manaBeforeCast);
            var result = resolver.Resolve(battle, actor, skill, [target]);
            if (result.LogEntries.All(entry => entry.Type != "AttackMissed")) return manaBeforeCast;
            battle.AdvanceToNextCombatant();
        }
        throw new InvalidOperationException("The scripted fixture did not land an attack.");
    }

    private static string[] Path(int branch, int rank) =>
        Enumerable.Range(1, rank).Select(index => ManeTalents.Node(branch, index)).ToArray();

    private static CombatantSkill Skill(Combatant actor, string key) => actor.Skills.Single(skill => skill.Key == key);

    private static (TacticalCombat Battle, Combatant Mane, Combatant Ally, Combatant Enemy, Combatant Other) Fight(
        int branch, bool final = false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var path = Path(branch, 5);
        var mane = Combatant.Create(CombatantId.New(), "ally.mane", "Mané", CombatantSide.Player,
            "GlassCannon", 100, 100, 0, 0, 100, 0, ManeTalents.Skills(final ? [.. path, ManeTalents.Final] : path),
            attackPower: 15, defense: 10, speed: 20, maxMana: 100, magicAttack: 14, sourceDefinitionKey: "character.mane");
        var ally = Combatant.Create(CombatantId.New(), "ally.test", "Allié", CombatantSide.Player,
            "Support", 90, 90, 0, 0, 100, 0, attackPower: 10, defense: 10, speed: 12, focus: 20, maxMana: 100);
        var enemy = Combatant.CreateEnemy("enemy.primary", "Cible", "Guard", 300,
            attackPower: 15, speed: 9, magicDefense: 8, mana: 100);
        var other = Combatant.CreateEnemy("enemy.secondary", "Autre cible", "Guard", 290,
            attackPower: 15, speed: 8, magicDefense: 8, mana: 100);
        var room = run.CurrentRoom;
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, room.Nodes.First().Id,
            [(mane, new(SideBattleRank.Front, 0)), (ally, new(SideBattleRank.Front, 1))],
            [(enemy, new(SideBattleRank.Front, 0)), (other, new(SideBattleRank.Front, 1))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        return (battle, mane, ally, enemy, other);
    }
}
