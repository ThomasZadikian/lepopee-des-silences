using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Application.Runs.TacticalCombat;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class MinaCombatKitTests
{
    [Theory]
    [InlineData("killer-queen", MinaCombatKit.Miniature, "Écho sentinelle")]
    [InlineData("the-world", MinaCombatKit.TheWorld, "Temps dérobé")]
    [InlineData("crazy-diamond", MinaCombatKit.Restoration, "Recomposition")]
    public void AtlasAndBattleExposeTheSameRenamedTechniques(string family, string skillKey, string name)
    {
        var tree = HeroTalentTrees.For("character.mina")!;
        var keys = Enumerable.Range(1, 5).Select(rank => $"mina.{family}.{rank}").Append("mina.final").ToArray();
        tree.ValidateSelection(keys).Should().Equal(keys);
        var skills = MinaCombatKit.Skills(keys);
        skills.Single(skill => skill.Key == MinaCombatKit.StandProud).DisplayName.Should().Be(tree.Innate.Name).And.Be("Rémanence");
        skills.Single(skill => skill.Key == skillKey).DisplayName.Should().Be(name);
        tree.Rings[3].Single(slot => slot.Talent.Key == $"mina.{family}.4").Talent.Name.Should().Be(name);
        skills.Single(skill => skill.Key == MinaCombatKit.GoldExperience).DisplayName.Should().Be(tree.Capstone!.Name).And.Be("Sillage d’or");
    }

    [Fact]
    public void ConstellationKeepsBombAndHealingTogetherAndGrantsOnlyTheChosenTechnique()
    {
        var (battle, mina, ally, enemy, _) = Fight(mixed: [
            "mina.killer-queen.1", "mina.crazy-diamond.2", "mina.crazy-diamond.3",
            "mina.the-world.4", "mina.the-world.5", "mina.final"
        ]);
        var skills = mina.Skills;
        skills.Select(skill => skill.Key).Should().Equal(
            MinaCombatKit.StandProud, MinaCombatKit.TheWorld, MinaCombatKit.GoldExperience);
        var innate = skills.Single(skill => skill.Key == MinaCombatKit.StandProud);
        innate.TargetingType.Should().Be("AllyOrEnemy");
        innate.Tags.Should().Contain("mina.killer-queen.1").And.Contain("mina.crazy-diamond.3");
        MinaCombatKit.Description(innate).Should().Contain("Pose une bombe").And.Contain("rend 10 %");
        MinaCombatKit.Description(skills.Single(skill => skill.Key == MinaCombatKit.TheWorld))
            .Should().Contain("5 % de dégâts subis");
        Land(battle, mina, innate, enemy);
        MinaCombatKit.Find(enemy, MinaCombatKit.PrimaryBomb).Should().NotBeNull();
        ally.ApplyVitalityDamage(20);
        new CombatSkillEffectResolver().Resolve(battle, mina, innate, [ally]);
        ally.CurrentVitality.Should().BeGreaterThan(80);
    }

    [Fact]
    public void StandProudIsInnateAndDoesNotRequireReachUnlessWorldBranch()
    {
        var (battle, mina, ally, enemy, _) = Fight();
        var skill = Skill(mina, MinaCombatKit.StandProud);
        skill.Category.Should().Be("Physical");
        SideBattleTargeting.LegalCenters(battle, mina, skill).Should().Contain(enemy).And.NotContain(ally);
        var position = battle.PositionOf(mina.Id.Value);
        Land(battle, mina, skill, enemy);
        battle.PositionOf(mina.Id.Value).Should().Be(position);
        battle.Allies.Should().HaveCount(2);
        battle.Enemies.Should().HaveCount(2);

        var (worldBattle, worldMina, _, worldEnemy, _) = Fight("the-world", 1);
        SideBattleTargeting.LegalCenters(worldBattle, worldMina, Skill(worldMina, MinaCombatKit.StandProud))
            .Should().NotContain(worldEnemy);
    }

    [Fact]
    public void DamagingInvocationsUseEffectivePhysicalAttackAndDefenseWithStationaryBearPresentation()
    {
        var (battle, mina, _, enemy, _) = Fight("crazy-diamond", 4);
        var standProud = Skill(mina, MinaCombatKit.StandProud);
        var restoration = Skill(mina, MinaCombatKit.Restoration);
        standProud.Category.Should().Be("Physical");
        standProud.BasePower.Should().Be(15);
        restoration.Category.Should().Be("Physical");
        restoration.BasePower.Should().Be(20);
        TacticalActionVisual.ForSkill(standProud).Should().Be(TacticalActionVisual.MinaBear);
        TacticalActionVisual.ForSkill(restoration).Should().Be(TacticalActionVisual.MinaBear);
        var heal = MinaCombatKit.StandProudHealing(standProud);
        heal.Category.Should().Be("Magic");
        heal.BasePower.Should().Be(10);
        TacticalActionVisual.ForSkill(heal).Should().Be("magic");
        MinaCombatKit.ApplyPassives(battle, mina);
        mina.EffectiveAttackPower.Should().BeGreaterThan(mina.BaseStatSnapshot.AttackPower);
        mina.EffectiveMagicAttack.Should().Be(mina.BaseStatSnapshot.MagicAttack);

        int Preview(CombatantSkill skill) => TacticalCombatRuntimeDto.FromDomain(battle).Allies
            .Single(unit => unit.Combatant.Id == mina.Id.Value).Combatant.Skills
            .Single(projected => projected.Key == skill.Key).TargetPreviews!
            .Single(target => target.TargetId == enemy.Id.Value).Amount;
        var standBefore = Preview(standProud);
        var restorationBefore = Preview(restoration);
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.magic-defense", "Défense magique",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 30, stat: CombatStat.MagicDefense, isPermanent: true));
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.magic-attack", "Attaque magique",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 20, stat: CombatStat.MagicAttack, isPermanent: true));
        Preview(standProud).Should().Be(standBefore);
        Preview(restoration).Should().Be(restorationBefore);

        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.phy-defense", "Défense physique",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 30, stat: CombatStat.Defense, isPermanent: true));
        var standWithDefense = Preview(standProud);
        var restorationWithDefense = Preview(restoration);
        standWithDefense.Should().BeLessThan(standBefore);
        restorationWithDefense.Should().BeLessThan(restorationBefore);
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.phy-attack", "Attaque physique",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 20, stat: CombatStat.AttackPower, isPermanent: true));
        Preview(standProud).Should().BeGreaterThan(standWithDefense);
        Preview(restoration).Should().BeGreaterThan(restorationWithDefense);
    }

    [Fact]
    public void PrimaryBombStacksItsFirstDamageAndKeepsItsFuseThroughReload()
    {
        var (battle, mina, _, enemy, _) = Fight("killer-queen", 3);
        var skill = Skill(mina, MinaCombatKit.StandProud);
        var before = enemy.CurrentVitality;
        Land(battle, mina, skill, enemy);
        var bomb = MinaCombatKit.Find(enemy, MinaCombatKit.PrimaryBomb)!;
        bomb.Magnitude.Should().Be(MinaCombatKit.Percent(before - enemy.CurrentVitality, 50));
        bomb.TickInterval.Should().Be(3 * CombatTime.TicksPerTurn);
        Land(battle, mina, skill, enemy);
        var combined = MinaCombatKit.Find(enemy, MinaCombatKit.PrimaryBomb)!;
        combined.Stacks.Should().Be(2);
        combined.NextTickAtTick.Should().Be(bomb.NextTickAtTick);
        combined.Magnitude.Should().Be(bomb.Magnitude);

        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            battle.EmotionalAffinityMatrix);
        var restoredEnemy = restored.Enemies.Single(unit => unit.Id == enemy.Id);
        MinaCombatKit.Find(restoredEnemy, MinaCombatKit.PrimaryBomb)!.NextTickAtTick.Should().Be(bomb.NextTickAtTick);
        MinaCombatKit.Find(restoredEnemy, MinaCombatKit.PrimaryBomb)!.Stacks.Should().Be(2);
    }

    [Fact]
    public void PrimaryBombSpreadsOnceToAdjacentRanksAndTheSpreadDoesNotRetrigger()
    {
        var (battle, mina, _, enemy, other) = Fight("killer-queen", 2);
        MinaCombatKit.ApplyStatus(battle, enemy, mina, MinaCombatKit.PrimaryBomb, "Bombe d’écho",
            20, 3, StatusEffectKind.DamageOverTime, tickEveryTurns: 3);

        for (var turn = 0; turn < 30 && enemy.CurrentVitality == enemy.MaxVitality; turn++)
            battle.AdvanceToNextCombatant();
        enemy.CurrentVitality.Should().Be(enemy.MaxVitality - 20);
        AssertDetonation(TacticalImpactRecorder.BuildTickEvents(battle), enemy.Id.Value, "primary");
        var spread = other.StatusEffects.Single(effect => effect.Key.StartsWith("mina.bomb.spread.", StringComparison.Ordinal));
        spread.TickInterval.Should().Be(2 * CombatTime.TicksPerTurn);
        spread.Magnitude.Should().Be(5);

        for (var turn = 0; turn < 30 && other.CurrentVitality == other.MaxVitality; turn++)
            battle.AdvanceToNextCombatant();
        other.CurrentVitality.Should().Be(other.MaxVitality - 5);
        AssertDetonation(TacticalImpactRecorder.BuildTickEvents(battle), other.Id.Value, "spread");
        enemy.StatusEffects.Should().NotContain(effect => effect.Key.StartsWith("mina.bomb.spread.", StringComparison.Ordinal));
    }

    private static void AssertDetonation(
        IReadOnlyList<TacticalCombatEventDto> events, Guid target, string kind)
    {
        var payload = JsonSerializer.SerializeToElement(events, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var cues = payload.EnumerateArray().Where(e => e.TryGetProperty("minaDetonations", out _))
            .SelectMany(e => e.GetProperty("minaDetonations").EnumerateArray()).ToArray();
        cues.Should().ContainSingle();
        cues[0].GetProperty("targetId").GetGuid().Should().Be(target);
        cues[0].GetProperty("kind").GetString().Should().Be(kind);
    }

    [Fact]
    public void MiniatureReactsBeforeAnAttackAndOnlyReducesMinasDamage()
    {
        var (battle, mina, ally, enemy, _) = Fight("killer-queen", 5);
        var resolver = new CombatSkillEffectResolver();
        var placement = resolver.Resolve(battle, mina, Skill(mina, MinaCombatKit.Miniature), [enemy]);
        TacticalImpactRecorder.ActionDetonations(placement.LogEntries).Should().BeNull();
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.phy-defense", "Défense physique",
            StatusEffectKind.StatModifier, 0, 0, magnitude: 20, stat: CombatStat.Defense, isPermanent: true));
        var oldEnemy = enemy.CurrentVitality;
        var oldMina = mina.CurrentVitality;
        var oldAlly = ally.CurrentVitality;
        var reaction = resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [ally, mina]);
        TacticalImpactRecorder.ActionDetonations(reaction.LogEntries).Should().Equal(
            new MinaDetonationDto(enemy.Id.Value, "miniature"));
        (oldEnemy - enemy.CurrentVitality).Should().Be(10);
        (oldMina - mina.CurrentVitality).Should().Be(MinaCombatKit.Percent(TacticalBasicAttack.DamageAgainst(enemy,mina), 75));
        (oldAlly - ally.CurrentVitality).Should().Be(TacticalBasicAttack.DamageAgainst(enemy,ally));
        MinaCombatKit.Find(enemy, MinaCombatKit.MiniatureMark).Should().BeNull();
        MinaCombatKit.Find(enemy, MinaCombatKit.MiniatureTrace)!.TickInterval.Should().Be(3 * CombatTime.TicksPerTurn);
    }

    [Fact]
    public void PeriodicMiniatureTraceDoesNotReplayTheDetonation()
    {
        var (battle, mina, _, enemy, _) = Fight("killer-queen", 5);
        MinaCombatKit.ApplyStatus(battle, enemy, mina, MinaCombatKit.MiniatureTrace, "Trace de l’Écho sentinelle",
            5, kind: StatusEffectKind.DamageOverTime, tickEveryTurns: 3);
        for (var turn = 0; turn < 30 && enemy.CurrentVitality == enemy.MaxVitality; turn++)
            battle.AdvanceToNextCombatant();

        enemy.CurrentVitality.Should().Be(enemy.MaxVitality - 5);
        TacticalImpactRecorder.BuildTickEvents(battle).Should().ContainSingle()
            .Which.MinaDetonations.Should().BeNull();
    }

    [Fact]
    public void MiniatureThatDefeatsTheAttackerStopsTheEntireAttack()
    {
        var (battle, mina, ally, enemy, _) = Fight("killer-queen", 4);
        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(battle, mina, Skill(mina, MinaCombatKit.Miniature), [enemy]);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality - 1);

        resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [ally, mina]);

        enemy.IsDefeated.Should().BeTrue();
        mina.CurrentVitality.Should().Be(mina.MaxVitality);
        ally.CurrentVitality.Should().Be(ally.MaxVitality);
    }

    [Fact]
    public void TimeStopSkipsOnlyOneActivationAndRetainsMinaReachForHerNextTurn()
    {
        var (battle, mina, ally, enemy, other) = Fight("the-world", 5);
        var resolver = new CombatSkillEffectResolver();
        var skill = Skill(mina, MinaCombatKit.StandProud);
        resolver.Resolve(battle, mina, Skill(mina, MinaCombatKit.TheWorld), [mina]);
        resolver.Resolve(battle, ally, TacticalBasicAttack.Descriptor, [enemy]);
        resolver.Resolve(battle, ally, TacticalBasicAttack.Descriptor, [enemy]);
        MinaCombatKit.Find(enemy, MinaCombatKit.WorldExposure)!.Magnitude.Should().Be(10);
        enemy.IsStunned.Should().BeTrue();

        battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(ally.Id.Value);
        battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(mina.Id.Value);
        battle.ActivationCounts[enemy.Id.Value].Should().Be(1);
        battle.ActivationCounts[other.Id.Value].Should().Be(1);
        enemy.IsStunned.Should().BeFalse();
        SideBattleTargeting.LegalCenters(battle, mina, skill).Should().Contain(enemy);

        battle.AdvanceToNextCombatant();
        SideBattleTargeting.LegalCenters(battle, mina, skill).Should().NotContain(enemy);
        battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(enemy.Id.Value);
    }

    [Fact]
    public void CrazyDiamondTreatsHealingAsTheSameSpellAndRestorationPullsWithoutStunning()
    {
        var (battle, mina, ally, enemy, _) = Fight("crazy-diamond", 5);
        var resolver = new CombatSkillEffectResolver();
        var skill = Skill(mina, MinaCombatKit.StandProud);
        SideBattleTargeting.LegalCenters(battle, mina, skill).Should().Contain(ally).And.Contain(enemy);
        ally.ApplyVitalityDamage(50);
        resolver.Resolve(battle, mina, skill, [ally]);
        ally.CurrentVitality.Should().Be(60);
        MinaCombatKit.Find(ally, "mina.diamond.power")!.Magnitude.Should().Be(5);
        Land(battle, mina, Skill(mina, MinaCombatKit.Restoration), enemy);
        battle.RankOf(enemy).Should().Be(SideBattleRank.Front);
        MinaCombatKit.BlocksRankMovement(enemy).Should().BeTrue();
        enemy.IsActivationBlocked.Should().BeFalse();
        MinaCombatKit.IncomingDamageMultiplier(enemy).Should().Be(1.15m);
    }

    [Fact]
    public void GoldExperienceStacksPermanentPercentagesAndCriticalModeCancelsOnlyMinaAreaImpact()
    {
        var (battle, mina, ally, enemy, _) = Fight("crazy-diamond", 5, final: true);
        var resolver = new CombatSkillEffectResolver();
        var gold = Skill(mina, MinaCombatKit.GoldExperience);
        resolver.Resolve(battle, mina, gold, [enemy]);
        resolver.Resolve(battle, mina, gold, [enemy]);
        resolver.Resolve(battle, mina, gold, [ally]);
        MinaCombatKit.Find(enemy, MinaCombatKit.GoldDamage)!.Stacks.Should().Be(2);
        MinaCombatKit.Find(enemy, MinaCombatKit.GoldDamage)!.PeekPerTickAmount(100).Should().Be(4);
        MinaCombatKit.Find(ally, MinaCombatKit.GoldHeal)!.IsPermanent.Should().BeTrue();
        MinaCombatKit.Find(ally, MinaCombatKit.GoldHeal)!.Magnitude.Should().Be(5);
        mina.ApplyVitalityDamage(mina.CurrentVitality - 9);
        SideBattleTargeting.LegalCenters(battle, mina, gold).Should().Equal(mina);
        mina.GainMana(100);
        resolver.Resolve(battle, mina, gold, [mina]);
        MinaCombatKit.Find(mina, MinaCombatKit.GoldHeal).Should().BeNull();

        var enemyBefore = enemy.CurrentVitality;
        Combatant[] observed = [enemy, mina, ally];
        var before = TacticalImpactRecorder.Capture(observed, true, battle);
        var attack = resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [mina, ally]);
        var impacts = TacticalImpactRecorder.Diff(before, observed, attack.LogEntries, battle);
        impacts.Single(impact => impact.CombatantId == mina.Id.Value).ReflectionCues.Should()
            .Equal(new TacticalReflectionCueDto("gold", "shield", enemy.Id.Value));
        impacts.Single(impact => impact.CombatantId == enemy.Id.Value).ReflectionCues.Should()
            .Equal(new TacticalReflectionCueDto("gold", "return", mina.Id.Value));
        impacts.Single(impact => impact.CombatantId == ally.Id.Value).ReflectionCues.Should().BeNull();

        mina.CurrentVitality.Should().Be(9);
        ally.CurrentVitality.Should().Be(100 - TacticalBasicAttack.DamageAgainst(enemy,ally));
        enemy.CurrentVitality.Should().Be(enemyBefore - MinaCombatKit.Percent(TacticalBasicAttack.DamageAgainst(enemy,mina), 10));
        MinaCombatKit.Find(mina, MinaCombatKit.GoldGuard).Should().BeNull();
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(1, 0)]
    public void GoldShieldConfirmsCancellationEvenIfNoReturnLands(int attackPower, int expectedGuardLost)
    {
        var (battle, mina, _, enemy, _) = Fight("crazy-diamond", 5, final: true);
        var resolver = new CombatSkillEffectResolver();
        mina.ApplyVitalityDamage(mina.CurrentVitality - 9);
        resolver.Resolve(battle, mina, Skill(mina, MinaCombatKit.GoldExperience), [mina]);
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.attack", "Attack modifier",
            StatusEffectKind.StatModifier, 0, 0, magnitude: attackPower - 20, stat: CombatStat.AttackPower, isPermanent: true));
        enemy.GainGuard(10);

        Combatant[] observed = [enemy, mina];
        var before = TacticalImpactRecorder.Capture(observed, true, battle);
        var hit = resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [mina]);
        var impacts = TacticalImpactRecorder.Diff(before, observed, hit.LogEntries, battle);

        impacts.Single(impact => impact.CombatantId == mina.Id.Value).ReflectionCues.Should()
            .Equal(new TacticalReflectionCueDto("gold", "shield", enemy.Id.Value));
        mina.CurrentVitality.Should().Be(9);
        enemy.Guard.Should().Be(10 - expectedGuardLost);
        if (expectedGuardLost == 0)
            impacts.Should().NotContain(impact => impact.CombatantId == enemy.Id.Value);
        else
            impacts.Single(impact => impact.CombatantId == enemy.Id.Value).ReflectionCues.Should()
                .Equal(new TacticalReflectionCueDto("gold", "return", mina.Id.Value));
    }

    [Fact]
    public void LethalGoldReflectionDoesNotCancelTheRestOfAnAreaAttack()
    {
        var (battle, mina, ally, enemy, _) = Fight("crazy-diamond", 5, final: true);
        var resolver = new CombatSkillEffectResolver();
        mina.ApplyVitalityDamage(mina.CurrentVitality - 9);
        resolver.Resolve(battle, mina, Skill(mina, MinaCombatKit.GoldExperience), [mina]);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality - 1);

        resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [mina, ally]);

        mina.CurrentVitality.Should().Be(9);
        ally.CurrentVitality.Should().Be(100 - TacticalBasicAttack.DamageAgainst(enemy,ally));
        enemy.IsDefeated.Should().BeTrue();
    }

    [Fact]
    public void UnaffordableGoldExperienceCannotConsumeVitalityOrChangeTheSelectedMode()
    {
        var (battle, mina, ally, _, _) = Fight("crazy-diamond", 5, final: true);
        mina.ApplyVitalityDamage(mina.CurrentVitality - 12);
        mina.SpendMana(mina.Mana - 23);
        var gold = Skill(mina, MinaCombatKit.GoldExperience);
        SideBattleTargeting.LegalCenters(battle, mina, gold).Should().Contain(ally);
        var projection=TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(a=>a.Combatant.Id==mina.Id.Value)
            .Combatant.Skills.Single(s=>s.Key==gold.Key);
        projection.LegalTargetIds.Should().BeEmpty();
        projection.UnavailableReason.Should().Contain("Mana insuffisant");

        var resolver=new CombatSkillEffectResolver();
        var act=()=>resolver.Resolve(battle, mina, gold, [ally]);
        act.Should().Throw<Leds.GameEngine.Domain.Common.DomainException>().WithMessage("*Mana insuffisant*");
        mina.CurrentVitality.Should().Be(12);
        mina.Mana.Should().Be(23);
        MinaCombatKit.Find(ally, MinaCombatKit.GoldHeal).Should().BeNull();
        MinaCombatKit.Find(mina, MinaCombatKit.GoldGuard).Should().BeNull();

        mina.GainMana(gold.ManaCost-mina.Mana);
        resolver.Resolve(battle, mina, gold, [ally]);

        mina.CurrentVitality.Should().Be(12, "mana is the only resource consumed");
        mina.Mana.Should().Be(0);
        MinaCombatKit.Find(ally, MinaCombatKit.GoldHeal).Should().NotBeNull();
        MinaCombatKit.Find(mina, MinaCombatKit.GoldGuard).Should().BeNull();
    }

    [Fact]
    public void MissingEarlierTalentsCannotGrantMinaTechniqueOrCapstone()
    {
        MinaCombatKit.Skills(["mina.killer-queen.4", "mina.final"]).Select(skill => skill.Key)
            .Should().Equal(MinaCombatKit.StandProud);
    }

    private static void Land(TacticalCombat battle, Combatant actor, CombatantSkill skill, Combatant target)
    {
        var resolver = new CombatSkillEffectResolver();
        for (var attempt = 0; attempt < 30; attempt++)
        {
            actor.GainMana(100);
            if (resolver.Resolve(battle, actor, skill, [target]).LogEntries.All(entry => entry.Type != "AttackMissed"))
                return;
            battle.AdvanceToNextCombatant();
        }
        throw new InvalidOperationException("The scripted fixture did not land an attack.");
    }

    private static CombatantSkill Skill(Combatant actor, string key) => actor.Skills.Single(skill => skill.Key == key);

    private static (TacticalCombat Battle, Combatant Mina, Combatant Ally, Combatant Enemy, Combatant Other) Fight(
        string? branch = null, int rank = 0, bool final = false, IReadOnlyCollection<string>? mixed = null)
    {
        var run = TestGameEngineFactory.CreateRun();
        var keys = Enumerable.Range(1, rank).Select(index => $"mina.{branch}.{index}").ToList();
        if (final) keys.Add("mina.final");
        var mina = Combatant.Create(CombatantId.New(), "ally.mina", "Mina", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 100, 0, MinaCombatKit.Skills(mixed ?? keys),
            attackPower: 20, defense: 10, speed: 20, maxMana: 100, magicAttack: 27, sourceDefinitionKey: "character.mina");
        var ally = Combatant.Create(CombatantId.New(), "ally.test", "Allié", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 100, 0, attackPower: 10, defense: 10, speed: 12, maxMana: 100);
        var enemy = Combatant.CreateEnemy("enemy.primary", "Cible", "Guard", 300,
            attackPower: 20, speed: 9);
        var other = Combatant.CreateEnemy("enemy.secondary", "Autre cible", "Guard", 290,
            attackPower: 15, speed: 8);
        var room = run.CurrentRoom;
        var battle = TacticalCombat.Create(CombatId.New(), run.Id, room.Id, room.Nodes.First().Id,
            [(mina, new(SideBattleRank.Back, 0)), (ally, new(SideBattleRank.Front, 1))],
            [(enemy, new(SideBattleRank.Back, 0)), (other, new(SideBattleRank.Middle, 1))],
            DateTime.UnixEpoch, emotionalAffinityMatrix: run.EmotionalAffinityMatrix);
        return (battle, mina, ally, enemy, other);
    }
}
