using Moq;
using Leds.SharedBuildingBlocks.Time;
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
        var tree = family=="killer-queen"?HeroTalentTrees.LegacyMina:family=="the-world"?HeroTalentTrees.MinaBeforeWind:HeroTalentTrees.MinaBeforeDark;
        var keys = Enumerable.Range(1, 5).Select(rank => $"mina.{family}.{rank}").Append("mina.final").ToArray();
        tree.ValidateSelection(keys).Should().Equal(keys);
        var skills = MinaCombatKit.LegacySkills(keys);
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

    [Fact]
    public void ReinforcementOffersThreeActiveSkillsAndKeepsNeutralPhysicalEcho()
    {
        var tree=HeroTalentTrees.For("character.mina")!;
        var keys=Enumerable.Range(1,5).Select(i=>$"mina.earth.{i}").ToArray();
        tree.ValidateSelection(keys).Should().NotContain("mina.final");
        var skills=MinaCombatKit.Skills(keys);
        skills.Should().Contain(s=>s.Key=="skill.mina.rengorgement"&&s.BasePower==7&&s.ManaCost==12&&s.Cooldown==2);
        skills.Should().Contain(s=>s.Key=="skill.mina.earth-strike"&&s.BasePower==7&&s.ManaCost==14&&s.Cooldown==2);
        skills.Should().Contain(s=>s.Key=="skill.mina.earth-golem"&&s.ManaCost==20&&s.Cooldown==5);
    }

    [Fact]
    public void RengorgementGrantsCanonicalGalvanizedEvenWhenBlindAndBriseGardeAddsPowerWithoutBypass()
    {
        var (battle,mina,_,enemy,_)=Fight("earth",2);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Blind,battle.StatusClockFor(mina.Id.Value)));
        var hp=enemy.CurrentVitality;
        resolver.Resolve(battle,mina,Skill(mina,MinaEarthTalents.Rengorgement),[enemy]);
        enemy.CurrentVitality.Should().Be(hp);
        mina.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.GalvanizedKey).Stacks.Should().Be(1);
        mina.EffectiveAttackPower.Should().Be(22);
        mina.EffectiveMagicAttack.Should().Be(30);
        var echo=Skill(mina,MinaCombatKit.StandProud);
        enemy.GainGuard(200);
        MinaEarthTalents.Power(mina,echo,enemy).Should().Be(19);
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.guard.accuracy","Précision de contrôle",StatusEffectKind.StatModifier,
            battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        var observed=battle.Allies.Concat(battle.Enemies).ToArray();
        var before=TacticalImpactRecorder.Capture(observed,includeStateEffects:true,combat:battle);
        var landed=resolver.Resolve(battle,mina,echo,[enemy]);
        var impact=TacticalImpactRecorder.Diff(before,observed,landed.LogEntries,battle).Single(i=>i.CombatantId==enemy.Id.Value);
        impact.GuardFractured.Should().BeTrue();
        impact.GuardBypassed.Should().BeFalse();
        enemy.CurrentVitality.Should().Be(hp);
        enemy.Guard.Should().BeLessThan(200).And.BeGreaterThan(0);
    }

    [Fact]
    public void MaterializationAddsOneProtectionStackAndPhysicalEarthDamageButNotOwnOrNeutralCasts()
    {
        var (battle,mina,ally,enemy,_)=Fight("earth",4);
        var spell=CombatantSkill.Create("test.earth.buff","Terre","Buff","SingleAlly","Buff",0,0,0,
            category:"Magic",emotionalRegister:"Earth",statusEffects:[CampaignStatusCatalog.Protection]);
        new CombatSkillEffectResolver().Resolve(battle,ally,spell,[mina]);
        mina.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.ProtectionKey).Stacks.Should().Be(2);
        var earth=CombatantSkill.Create("test.earth.hit","Terre","Damage","SingleEnemy","Damage",0,0,10,
            category:"Physical",emotionalRegister:"Earth");
        MinaEarthTalents.ReinforcementDamage(battle,ally,earth).Should().Be(1.10m);
        MinaEarthTalents.ReinforcementDamage(battle,mina,earth).Should().Be(1m);
        MinaEarthTalents.ReinforcementDamage(battle,ally,TacticalBasicAttack.For(ally)).Should().Be(1m);
        MinaEarthTalents.Bleeds(Skill(mina,MinaEarthTalents.Strike),.099).Should().BeTrue();
        MinaEarthTalents.Bleeds(Skill(mina,MinaEarthTalents.Strike),.10).Should().BeFalse();
    }

    [Fact]
    public void GolemIsTemporaryNoInitiativeNoPartySlotAndDirectAttacksAreRedirectedButAreaHitsEveryone()
    {
        var (battle,mina,ally,enemy,_)=Fight("earth",5);
        var resolver=new CombatSkillEffectResolver();
        var cast=resolver.Resolve(battle,mina,Skill(mina,MinaEarthTalents.Golem),[mina]);
        var golem=battle.ActiveMinaGolem!;
        golem.CurrentVitality.Should().Be(100);golem.Guard.Should().Be(20);
        golem.CharacterInstanceId.Should().BeNull();
        cast.PrimaryEvents!.Single().SpawnedId.Should().Be(golem.Id.Value);
        battle.RankOf(golem).Should().Be(SideBattleRank.Front);
        battle.InitiativeOrder.Should().NotContain(golem.Id.Value);
        SideBattleTargeting.LegalCenters(battle,enemy,TacticalBasicAttack.For(enemy)).Should().Equal(golem);
        var hp=ally.CurrentVitality;
        resolver.Resolve(battle,enemy,TacticalBasicAttack.For(enemy),[ally]);
        ally.CurrentVitality.Should().Be(hp);
        (golem.CurrentVitality+golem.Guard).Should().BeLessThan(120);
        var area=CombatantSkill.Create("test.earth.aoe","Zone","Damage","AllEnemies","Damage",0,0,10,
            category:"Magic",emotionalRegister:"Earth",tacticalAreaShape:TacticalAreaShape.Map);
        SideBattleTargeting.ResolveTargets(battle,enemy,area,enemy.Id.Value).Should().Contain(mina).And.Contain(ally).And.Contain(golem);
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle,battle.RunId.Value),battle.EmotionalAffinityMatrix);
        restored.ActiveMinaGolem!.Id.Should().Be(golem.Id);
        restored.InitiativeOrder.Should().NotContain(golem.Id.Value);
        restored.MinaGolemOwner(restored.ActiveMinaGolem!)!.Id.Should().Be(mina.Id);
        restored.CannotRevive.Should().Contain(golem.Id.Value);
    }

    [Fact]
    public void GolemSurvivesTwoOwnerTurnsThenGrantsGuardOnceAndReturns()
    {
        var (battle,mina,ally,_,_)=Fight("earth",5);
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,mina,Skill(mina,MinaEarthTalents.Golem),[mina]);
        var golem=battle.ActiveMinaGolem!;
        var events=new List<TacticalCombatEventDto>();var logs=new List<Leds.GameEngine.Application.Combats.Actions.CombatLogEntryDto>();
        var castClock=battle.StatusClockFor(mina.Id.Value);
        while(battle.StatusClockFor(mina.Id.Value)<castClock+CombatTime.TicksPerTurn)battle.AdvanceToNextCombatant();
        events.AddRange(new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]).PlayWhileEnemyHasInitiative(battle).Events);
        battle.ActiveMinaGolem.Should().Be(golem);events.Should().BeEmpty();
        while(battle.StatusClockFor(mina.Id.Value)<castClock+2*CombatTime.TicksPerTurn)battle.AdvanceToNextCombatant();
        events.AddRange(new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]).PlayWhileEnemyHasInitiative(battle).Events);
        battle.ActiveMinaGolem.Should().BeNull();golem.IsDefeated.Should().BeTrue();
        mina.Guard.Should().Be(15);ally.Guard.Should().Be(15);
        events.Single().SkillKey.Should().Be(MinaEarthTalents.Return);
        events.AddRange(new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]).PlayWhileEnemyHasInitiative(battle).Events);
        mina.Guard.Should().Be(15);events.Should().ContainSingle();
    }

    [Fact]
    public void GolemDestroyedExplodesOnceAndWeakensBothAttacksWithoutAwardingGuard()
    {
        var (battle,mina,ally,enemy,other)=Fight("earth",5);
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,mina,Skill(mina,MinaEarthTalents.Golem),[mina]);
        var golem=battle.ActiveMinaGolem!;
        golem.ApplyDamage(120);
        battle.OnCombatantDefeated(golem.Id.Value);
        var events=new List<TacticalCombatEventDto>();var logs=new List<Leds.GameEngine.Application.Combats.Actions.CombatLogEntryDto>();
        events.AddRange(new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]).PlayWhileEnemyHasInitiative(battle).Events);
        events.Single().SkillKey.Should().Be(MinaEarthTalents.Burst);
        enemy.CurrentVitality.Should().BeLessThan(enemy.MaxVitality);other.CurrentVitality.Should().BeLessThan(other.MaxVitality);
        mina.EffectiveAttackPower.Should().Be(18);mina.EffectiveMagicAttack.Should().Be(24);
        mina.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.WeakenedKey).Magnitude.Should().Be(-10);
        ally.Guard.Should().Be(0);
        events.AddRange(new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]).PlayWhileEnemyHasInitiative(battle).Events);
        events.Should().ContainSingle();
    }

    [Fact]
    public void LethalAreaFinishesEveryImpactBeforeTheGolemBurstCanKillItsCaster()
    {
        var (battle,mina,ally,enemy,other)=Fight("earth",5);
        var resolver=new CombatSkillEffectResolver();
        resolver.Resolve(battle,mina,Skill(mina,MinaEarthTalents.Golem),[mina]);
        var golem=battle.ActiveMinaGolem!;
        golem.DebugSetVitals(1,0);
        enemy.DebugSetVitals(1,0);
        enemy.ApplyStatusEffect(CombatStatusEffect.Create("test.area.accuracy","Précision de contrôle",
            StatusEffectKind.StatModifier,battle.StatusClockFor(enemy.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        var attack=CombatantSkill.Create("test.enemy.area","Onde de contrôle","Damage","AllEnemies","Damage",
            0,0,10,category:"Magic",emotionalRegister:"Earth",tacticalAreaShape:TacticalAreaShape.Map);
        var targets=SideBattleTargeting.ResolveTargets(battle,enemy,attack,enemy.Id.Value)
            .OrderBy(t=>t==golem?0:1).ToArray();
        targets.Should().Contain(golem).And.Contain(mina).And.Contain(ally);
        var area=resolver.Resolve(battle,enemy,attack,targets);
        area.AllyRedirects.Should().BeNullOrEmpty();
        golem.IsDefeated.Should().BeTrue();
        mina.CurrentVitality.Should().BeLessThan(mina.MaxVitality);
        ally.CurrentVitality.Should().BeLessThan(ally.MaxVitality);
        enemy.CurrentVitality.Should().Be(1);
        mina.StatusEffects.Should().NotContain(e=>e.Key==CampaignStatusCatalog.WeakenedKey);
        var driver=new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]);
        var burst=driver.PlayWhileEnemyHasInitiative(battle).Events;
        burst.Should().ContainSingle(e=>e.SkillKey==MinaEarthTalents.Burst);
        enemy.IsDefeated.Should().BeTrue();
        other.CurrentVitality.Should().BeLessThan(other.MaxVitality);
        mina.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.WeakenedKey).Stacks.Should().Be(1);
        ally.Guard.Should().Be(0);
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().NotContain(e=>e.SkillKey==MinaEarthTalents.Burst||e.SkillKey==MinaEarthTalents.Return);
    }

    [Fact]
    public void RetiredFirstBranchRefundsOnlyInvalidSuffixWithoutLosingExperience()
    {
        var snapshot=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,
          [new("character.mina",6500,3,0,0,["mina.the-world.1","mina.crazy-diamond.2","mina.killer-queen.3"])],["find/old"]);
        // This legacy sequence had an unmet bomb prerequisite and must not silently migrate.
        var invalid=()=>Leds.GameEngine.Application.Progression.JourneyExperience.Restore(snapshot);
        invalid.Should().Throw<InvalidDataException>();
        // A retired first-rank bomb build is valid and refunded entirely.
        var valid=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,[new("character.mina",6500,3,0,0,["mina.killer-queen.1","mina.crazy-diamond.2","mina.crazy-diamond.3"])],["find/old"]);
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(valid);
        restored.Read("character.mina").Talents.Should().BeEmpty();
        restored.Read("character.mina").Available.Should().Be(3);
        restored.HasDiscovery("old").Should().BeTrue();
    }

    [Fact]
    public void CuttingPawsReplacesSecondBranchAndUnlocksPhysicalWindTechnique()
    {
        var tree=HeroTalentTrees.For("character.mina")!;
        var keys=Enumerable.Range(1,5).Select(i=>$"mina.wind.{i}").ToArray();
        tree.ValidateSelection(keys).Should().NotContain("mina.final");
        var skills=MinaCombatKit.Skills(keys);
        skills.Single(s=>s.Key==MinaCombatKit.StandProud).EmotionalRegister.Should().Be("wind");
        skills.Should().Contain(s=>s.Key=="skill.mina.whirlwind"&&s.Category=="Physical"&&s.BasePower==8&&s.ManaCost==12&&s.Cooldown==2);
    }

    [Fact]
    public void WhirlwindRollsRealIndependentHitsAndSpendsManaOnce()
    {
        var (battle,mina,_,enemy,other)=Fight("wind",5);
        var skill=Skill(mina,MinaWindTalents.Whirlwind);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.wind.accuracy","Précision de contrôle",StatusEffectKind.StatModifier,
            battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        var targets=SideBattleTargeting.ResolveTargets(battle,mina,skill,mina.Id.Value);
        targets.Should().Contain(enemy).And.Contain(other).And.HaveCount(2);
        var before=mina.Mana;
        var result=resolver.Resolve(battle,mina,skill,targets);
        mina.Mana.Should().Be(before-12);
        var casts=result.PrimaryEvents!.Where(e=>e.SkillKey==skill.Key).ToArray();
        casts.Length.Should().BeInRange(2,4);
        casts.Select(e=>e.StrikeNumber).Should().Equal(Enumerable.Range(1,casts.Length));
        casts.Should().OnlyContain(e=>e.StrikeTotal==casts.Length);
        casts.Should().OnlyContain(e=>e.Impacts.Count(i=>i.VitalityDelta>0)==2);
        foreach(var target in targets)
        {
            int expected=Enumerable.Range(1,casts.Length).Count(i=>
                Leds.GameEngine.Domain.Combats.Typing.DeterministicCombatRoll.UnitInterval(
                    $"mina-wind-bleed|hit|{battle.Id.Value:N}|{battle.TurnNumber}|{mina.Id.Value:N}|{target.Id.Value:N}|{skill.Key}|strike:{i}")<.10);
            CampaignStatusCatalog.Stacks(target,CampaignStatusCatalog.BleedingKey).Should().Be(expected);
            if(expected>0)target.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.BleedingKey).ExpiresAtTick
                .Should().Be(battle.StatusClockFor(target.Id.Value)+5*CombatTime.TicksPerTurn);
        }
        MinaWindTalents.HitCount(0).Should().Be(2);MinaWindTalents.HitCount(.5).Should().Be(3);MinaWindTalents.HitCount(.999).Should().Be(4);
        var magnitude=CombatSkillEffectResolver.PreviewMagnitude(battle,mina,skill);
        magnitude.Hits.Should().Be(2);magnitude.MaxHits.Should().Be(4);
        magnitude.EstimatedDamageMax.Should().Be(2*magnitude.EstimatedDamage);
    }

    [Fact]
    public void WindEchoKeepsOriginalBearCueAndChecksDeepWoundsOnAlreadyBleedingTargets()
    {
        var (battle,mina,ally,enemy,_)=Fight("wind",5);
        var echo=Skill(mina,MinaCombatKit.StandProud);
        echo.Category.Should().Be("Physical");
        TacticalActionVisual.ForSkill(echo).Should().Be(TacticalActionVisual.MinaBear);
        MinaWindTalents.Cuts(mina,echo,.149).Should().BeTrue();
        MinaWindTalents.Cuts(mina,echo,.15).Should().BeFalse();
        MinaWindTalents.DeepWounds(mina,enemy).Should().Be(1m);
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,battle.StatusClockFor(enemy.Id.Value),ally.Id.Value));
        MinaWindTalents.DeepWounds(mina,enemy).Should().Be(1.10m);
        MinaWindTalents.DeepWounds(ally,enemy).Should().Be(1m);
        var whirl=Skill(mina,MinaWindTalents.Whirlwind);
        MinaWindTalents.Cuts(mina,whirl,.099).Should().BeTrue();
        MinaWindTalents.Cuts(mina,whirl,.10).Should().BeFalse();
    }

    [Fact]
    public void BlessedWoundsUsesOnlyMinasActualBleedShareAfterGuardAndOverkill()
    {
        var (battle,mina,ally,enemy,_)=Fight("wind",5);
        mina.ApplyVitalityDamage(50);mina.SpendMana(50);
        // Two independent sources, the same canonical periodic key and expiry.
        var clock=battle.StatusClockFor(enemy.Id.Value);
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,clock,mina.Id.Value));
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,clock,ally.Id.Value));
        // At most six HP lost regardless of how much overkill the two stacks produce.
        enemy.DebugSetVitals(6,5);
        var hp=mina.CurrentVitality;var mp=mina.Mana;
        for(int i=0;i<6&&enemy.CurrentVitality>0;i++)battle.AdvanceToNextCombatant();
        enemy.IsDefeated.Should().BeTrue();
        var activation=battle.ActivationStatusTicks.Single(a=>a.CombatantId==enemy.Id.Value);
        var tick=activation.Ticks.Single(t=>!t.Expired&&t.EffectKey==CampaignStatusCatalog.BleedingKey);
        tick.SourceVitalityDamage!.Sum(s=>s.VitalityDamage).Should().Be(6);
        var own=tick.SourceVitalityDamage!.Single(s=>s.SourceId==mina.Id.Value).VitalityDamage;
        var recover=MinaWindTalents.Recovery(own);
        mina.CurrentVitality.Should().Be(hp+recover);mina.Mana.Should().Be(mp+recover);
        var eventTick=TacticalImpactRecorder.BuildTickEvents(battle).Single(e=>e.ActorId==enemy.Id.Value);
        var gain=eventTick.Impacts.Single(i=>i.CombatantId==mina.Id.Value);
        gain.VitalityDelta.Should().Be(-recover);gain.ManaRestored.Should().Be(recover);
        var other=tick.SourceVitalityDamage!.Single(s=>s.SourceId==ally.Id.Value);
        other.VitalityDamage.Should().BeGreaterThan(0);
    }

    [Fact]
    public void BlessedWoundsDoesNotRecoverOnSomeoneElsesBleedNorOnFullyGuardedTick()
    {
        var (battle,mina,ally,enemy,other)=Fight("wind",5);
        mina.ApplyVitalityDamage(30);mina.SpendMana(25);
        var hp=mina.CurrentVitality;var pm=mina.Mana;
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,battle.StatusClockFor(enemy.Id.Value),ally.Id.Value));
        other.GainGuard(250);
        other.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,battle.StatusClockFor(other.Id.Value),mina.Id.Value));
        while(battle.ActiveCombatantId!=other.Id.Value)battle.AdvanceToNextCombatant();
        mina.CurrentVitality.Should().Be(hp);mina.Mana.Should().Be(pm);
        battle.ActivationStatusTicks.SelectMany(x=>x.BleedingRecoveries??[]).Should().BeEmpty();
    }

    [Fact]
    public void BlessedWoundsRespectsHealingLawButStillRestoresMana()
    {
        var (battle,mina,_,enemy,_)=Fight("wind",5,healingBlocked:true);
        mina.ApplyVitalityDamage(50);mina.SpendMana(50);
        int hp=mina.CurrentVitality,mp=mina.Mana;
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,battle.StatusClockFor(enemy.Id.Value),mina.Id.Value));
        while(battle.ActiveCombatantId!=enemy.Id.Value)battle.AdvanceToNextCombatant();
        mina.CurrentVitality.Should().Be(hp);mina.Mana.Should().BeGreaterThan(mp);
        var recovery=battle.ActivationStatusTicks.SelectMany(x=>x.BleedingRecoveries??[]).Single();
        recovery.Vitality.Should().Be(0);recovery.Mana.Should().BeGreaterThan(0);
    }

    [Fact]
    public void MixedEarthAndWindBuildRecoversFromActualEarthStrikeBleedingWithoutWindSpells()
    {
        var tree = HeroTalentTrees.For("character.mina")!;
        var keys = tree.ValidateSelection(["mina.earth.1", "mina.earth.2", "mina.earth.3", "mina.earth.4", "mina.wind.5"]);
        var (battle,mina,_,enemy,_)=Fight("earth", mixed:keys, earthBleedProof:true);
        mina.Skills.Should().NotContain(s=>s.Key==MinaWindTalents.Whirlwind);
        MinaWindTalents.Has(mina,1).Should().BeFalse();
        MinaWindTalents.Has(mina,5).Should().BeTrue();
        mina.ApplyVitalityDamage(50);
        mina.SpendMana(30);
        var strike=Skill(mina,MinaEarthTalents.Strike);
        var targets=SideBattleTargeting.ResolveTargets(battle,mina,strike,mina.Id.Value);
        new CombatSkillEffectResolver().Resolve(battle,mina,strike,targets);
        CampaignStatusCatalog.Stacks(enemy,CampaignStatusCatalog.BleedingKey).Should().Be(1);
        int hp=mina.CurrentVitality,mp=mina.Mana;
        for(int i=0;i<6&&battle.ActiveCombatantId!=enemy.Id.Value;i++)battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(enemy.Id.Value);
        var activation=battle.ActivationStatusTicks.Single(a=>a.CombatantId==enemy.Id.Value);
        var bleed=activation.Ticks.Single(t=>!t.Expired&&t.EffectKey==CampaignStatusCatalog.BleedingKey);
        var own=bleed.SourceVitalityDamage!.Single(s=>s.SourceId==mina.Id.Value).VitalityDamage;
        var expected=MinaWindTalents.Recovery(own);
        expected.Should().BeGreaterThan(0);
        mina.CurrentVitality.Should().Be(hp+expected);
        mina.Mana.Should().Be(mp+expected);
        activation.BleedingRecoveries.Should().ContainSingle(r=>r.RecipientId==mina.Id.Value&&r.Vitality==expected&&r.Mana==expected);
    }

    [Fact]
    public void WindUpgradeRequiresOnlyTheNamedSpellAndDeepWoundsCanBeMixedWithEarth()
    {
        var tree=HeroTalentTrees.For("character.mina")!;
        Action invalid=()=>tree.ValidateSelection(["mina.earth.1","mina.earth.2","mina.wind.3","mina.wind.4"]);
        invalid.Should().Throw<Leds.GameEngine.Application.Common.Exceptions.ConflictException>();
        var keys=tree.ValidateSelection(["mina.earth.1","mina.wind.2","mina.earth.3","mina.wind.4","mina.earth.5"]);
        MinaCombatKit.Skills(keys).Should().Contain(s=>s.Key==MinaWindTalents.Whirlwind)
            .And.Contain(s=>s.Key==MinaEarthTalents.Strike);
        var mixed=tree.ValidateSelection(["mina.earth.1","mina.earth.2","mina.wind.3","mina.earth.4","mina.wind.5"]);
        var (battle,mina,ally,enemy,_)=Fight("earth",mixed:mixed);
        mina.ApplyVitalityDamage(50);mina.SpendMana(30);
        var hp=mina.CurrentVitality;var mp=mina.Mana;
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Bleeding,battle.StatusClockFor(enemy.Id.Value),ally.Id.Value));
        MinaWindTalents.DeepWounds(mina,enemy).Should().Be(1.10m);
        for(int i=0;i<6&&battle.ActiveCombatantId!=enemy.Id.Value;i++)battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(enemy.Id.Value);
        mina.CurrentVitality.Should().Be(hp);mina.Mana.Should().Be(mp);
        battle.ActivationStatusTicks.SelectMany(x=>x.BleedingRecoveries??[]).Should().BeEmpty();
    }

    [Fact]
    public void ObscurityTreeHasAllFiveNodesAndKeepsEchoPhysical()
    {
        var tree=HeroTalentTrees.For("character.mina")!;
        var keys=tree.ValidateSelection(Enumerable.Range(1,5).Select(i=>$"mina.dark.{i}").ToArray());
        var skills=MinaCombatKit.Skills(keys);
        skills.Single(s=>s.Key==MinaCombatKit.StandProud).EmotionalRegister.Should().Be("darkness");
        skills.Single(s=>s.Key==MinaCombatKit.StandProud).Category.Should().Be("Physical");
        skills.Should().Contain(s=>s.Key=="skill.mina.shadow-mark"&&s.BasePower==2&&s.ManaCost==14&&s.Cooldown==4);
        skills.Should().Contain(s=>s.Key=="skill.mina.dark-vows"&&s.ManaCost==19&&s.Cooldown==3);
        keys.Should().NotContain("mina.final");
    }

    [Fact]
    public void ShadowEchoIsSeparateActualHitAndCostsOnlyOneCast()
    {
        var (battle,mina,_,enemy,_)=Fight("dark",1);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.dark.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        int before=enemy.CurrentVitality,mp=mina.Mana;
        var result=resolver.Resolve(battle,mina,Skill(mina,MinaCombatKit.StandProud),[enemy]);
        result.PrimaryImpacts.Should().NotBeNull();
        var primary=result.PrimaryImpacts!.Single(i=>i.CombatantId==enemy.Id.Value).VitalityDelta;
        primary.Should().BeGreaterThan(0);
        var second=result.FollowUpEvents!.Single(e=>e.SkillKey==MinaDarkTalents.EchoSkill);
        second.Impacts.Single(i=>i.CombatantId==enemy.Id.Value).VitalityDelta.Should().Be(MinaDarkTalents.EchoDamage(primary));
        enemy.CurrentVitality.Should().Be(before-primary-MinaDarkTalents.EchoDamage(primary));
        mina.Mana.Should().Be(mp-12);
    }

    [Fact]
    public void ShadowMarkStoresActualVitalityPersistsOnDeathAndReleasesOnceAfterTwoOwnerTurns()
    {
        var (battle,mina,_,enemy,other)=Fight("dark",2);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.dark.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        int before=enemy.CurrentVitality;
        resolver.Resolve(battle,mina,Skill(mina,MinaDarkTalents.MarkSkill),[enemy]);
        int initial=before-enemy.CurrentVitality;
        MinaDarkTalents.Mark(enemy)!.Magnitude.Should().Be(initial);
        enemy.GainGuard(10);enemy.ApplyDamage(10);
        MinaDarkTalents.Mark(enemy)!.Magnitude.Should().Be(initial);
        enemy.ApplyVitalityDamage(20);
        MinaDarkTalents.Mark(enemy)!.Magnitude.Should().Be(initial+20);
        // Keep the new holder's real remaining vitality small to prove an overkill is not stored.
        enemy.DebugSetVitals(7,0);
        enemy.ApplyDamage(1000);
        battle.OnCombatantDefeated(enemy.Id.Value);
        MinaDarkTalents.Mark(enemy)!.Magnitude.Should().Be(initial+27);
        int otherBefore=other.CurrentVitality,clock=battle.StatusClockFor(mina.Id.Value);
        var driver=new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]);
        for(int i=0;i<12&&battle.StatusClockFor(mina.Id.Value)<clock+CombatTime.TicksPerTurn;i++)battle.AdvanceToNextCombatant();
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().NotContain(e=>e.SkillKey==MinaDarkTalents.BurstSkill);
        for(int i=0;i<12&&battle.StatusClockFor(mina.Id.Value)<clock+2*CombatTime.TicksPerTurn;i++)battle.AdvanceToNextCombatant();
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().ContainSingle(e=>e.SkillKey==MinaDarkTalents.BurstSkill);
        other.CurrentVitality.Should().Be(otherBefore-MinaDarkTalents.BurstDamage(initial+27));
        MinaDarkTalents.Mark(enemy).Should().BeNull();
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().NotContain(e=>e.SkillKey==MinaDarkTalents.BurstSkill);
    }

    [Fact]
    public void DarkVowsPaysVitalityBoostsAttacksAndPrayerRefundsHalfActualSacrifices()
    {
        var (battle,mina,_,enemy,_)=Fight("dark",5);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.dark.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        mina.GainGuard(80);
        resolver.Resolve(battle,mina,Skill(mina,MinaDarkTalents.VowsSkill),[mina]);
        mina.CurrentVitality.Should().Be(85);mina.Guard.Should().Be(80);mina.Mana.Should().Be(81);
        MinaDarkTalents.DamageMultiplier(mina).Should().Be(1.25m);
        var clock=battle.StatusClockFor(mina.Id.Value);
        resolver.Resolve(battle,mina,Skill(mina,MinaCombatKit.StandProud),[enemy]);
        mina.CurrentVitality.Should().Be(82);
        MinaDarkTalents.Vows(mina)!.Magnitude.Should().Be(18);
        CampaignStatusCatalog.Stacks(enemy,CampaignStatusCatalog.PoisonKey).Should().Be(1);
        // Avoid unrelated poison kills or autonomous enemy action during the clock proof.
        var driver=new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]);
        for(int i=0;i<30&&battle.StatusClockFor(mina.Id.Value)<clock+5*CombatTime.TicksPerTurn;i++)battle.AdvanceToNextCombatant();
        MinaDarkTalents.Vows(mina).Should().NotBeNull();
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().NotContain(e=>e.SkillKey==MinaDarkTalents.PrayerSkill);
        battle.AdvanceToNextCombatant();
        driver.PlayWhileEnemyHasInitiative(battle).Events.Should().ContainSingle(e=>e.SkillKey==MinaDarkTalents.PrayerSkill);
        mina.CurrentVitality.Should().Be(91);
        MinaDarkTalents.Vows(mina).Should().BeNull();
        MinaDarkTalents.DamageMultiplier(mina).Should().Be(1m);
    }

    [Fact]
    public void StoredDarkCountersSurvivePersistenceAndVowsBoostOnlyMinasOwnPoison()
    {
        var (battle,mina,ally,enemy,_)=Fight("dark",5);
        var resolver=new CombatSkillEffectResolver();
        mina.ApplyStatusEffect(CombatStatusEffect.Create("test.dark.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(mina.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        resolver.Resolve(battle,mina,Skill(mina,MinaDarkTalents.VowsSkill),[mina]);
        resolver.Resolve(battle,mina,Skill(mina,MinaDarkTalents.MarkSkill),[enemy]);
        var vow=MinaDarkTalents.Vows(mina)!;var mark=MinaDarkTalents.Mark(enemy)!;
        enemy.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,battle.StatusClockFor(enemy.Id.Value),ally.Id.Value));
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle,battle.RunId.Value),battle.EmotionalAffinityMatrix);
        var m=restored.Allies.Single(a=>a.Id==mina.Id);var foe=restored.Enemies.Single(a=>a.Id==enemy.Id);
        MinaDarkTalents.Vows(m)!.Magnitude.Should().Be(vow.Magnitude);
        MinaDarkTalents.Mark(foe)!.Magnitude.Should().Be(mark.Magnitude);
        MinaDarkTalents.Mark(foe)!.ExpiresAtTick.Should().Be(mark.ExpiresAtTick);
        for(int i=0;i<6&&restored.ActiveCombatantId!=foe.Id.Value;i++)restored.AdvanceToNextCombatant();
        var tick=restored.ActivationStatusTicks.Single(a=>a.CombatantId==foe.Id.Value).Ticks.Single(t=>t.EffectKey==CampaignStatusCatalog.PoisonKey&&!t.Expired);
        int own=tick.SourceVitalityDamage!.Single(s=>s.SourceId==mina.Id.Value).VitalityDamage;
        int other=tick.SourceVitalityDamage!.Single(s=>s.SourceId==ally.Id.Value).VitalityDamage;
        own.Should().Be(26);other.Should().Be(21);
        MinaDarkTalents.Mark(foe)!.Magnitude.Should().Be(mark.Magnitude+own+other);
    }

    [Fact]
    public void RetiredRaccommodageRefundsSuffixWhilePreservingValidEarthAndWindChoices()
    {
        var save=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,
          [new("character.mina",6500,3,0,0,["mina.earth.1","mina.wind.2","mina.crazy-diamond.3"])],["find/old"]);
        // Raccommodage 3 required its rank 2; reject the impossible archived tree.
        Action invalid=()=>Leds.GameEngine.Application.Progression.JourneyExperience.Restore(save);
        invalid.Should().Throw<InvalidDataException>();
        var valid=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,
          [new("character.mina",6500,3,0,0,["mina.earth.1","mina.crazy-diamond.2","mina.wind.3"])],["find/old"]);
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(valid);
        restored.Read("character.mina").Talents.Should().Equal("mina.earth.1");
        restored.Read("character.mina").Available.Should().Be(2);
        restored.HasDiscovery("old").Should().BeTrue();
    }

    [Fact]
    public void RetiredContretempsRefundsSuffixWhilePreservingEarthSelection()
    {
        var save=new Leds.GameEngine.Application.Progression.JourneySnapshot(1,
          [new("character.mina",6500,3,0,0,["mina.earth.1","mina.the-world.2","mina.earth.3"])],["find/old"]);
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(save);
        restored.Read("character.mina").Talents.Should().Equal("mina.earth.1");
        restored.Read("character.mina").Available.Should().Be(2);
        restored.HasDiscovery("old").Should().BeTrue();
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
        string? branch = null, int rank = 0, bool final = false, IReadOnlyCollection<string>? mixed = null,bool healingBlocked=false,bool earthBleedProof=false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var keys = Enumerable.Range(1, rank).Select(index => $"mina.{branch}.{index}").ToList();
        if (final) keys.Add("mina.final");
        var mina = Combatant.Create(CombatantId.New(), "ally.mina", "Mina", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 100, 0, MinaCombatKit.LegacySkills(mixed ?? keys),
            attackPower: 20, defense: 10, speed: 20, maxMana: 100, magicAttack: 27, sourceDefinitionKey: "character.mina");
        var ally = Combatant.Create(CombatantId.New(), "ally.test", "Allié", CombatantSide.Player,
            "Support", 100, 100, 0, 0, 100, 0, attackPower: 10, defense: 10, speed: 12, maxMana: 100);
        var enemy = Combatant.CreateEnemy("enemy.primary", "Cible", "Guard", branch=="wind"?1000:300,
            attackPower: 20, speed: 9);
        var other = Combatant.CreateEnemy("enemy.secondary", "Autre cible", "Guard", branch=="wind"?1000:290,
            attackPower: 15, speed: 8);
        var room = run.CurrentRoom;
        var combatId=CombatId.New();
        if(earthBleedProof)
        {
            // Select a deterministic landed Earth Strike with a successful bleed roll.
            // No production randomness or state is overridden.
            for(int i=1;;i++)
            {
                combatId=new CombatId(new Guid(i,0,0,new byte[8]));
                var seed=$"hit|{combatId.Value:N}|1|{mina.Id.Value:N}|{enemy.Id.Value:N}|{MinaEarthTalents.Strike}";
                if(Leds.GameEngine.Domain.Combats.Typing.DeterministicCombatRoll.UnitInterval(seed)<.5
                    &&Leds.GameEngine.Domain.Combats.Typing.DeterministicCombatRoll.UnitInterval("mina-earth-bleed|"+seed)<.10)break;
            }
        }
        var battle = TacticalCombat.Create(combatId, run.Id, room.Id, room.Nodes.First().Id,
            [(mina, new(SideBattleRank.Back, 0)), (ally, new(SideBattleRank.Front, 1))],
            [(enemy, new(SideBattleRank.Back, 0)), (other, new(SideBattleRank.Middle, 1))],
            DateTime.UnixEpoch, healingBlocked:healingBlocked, emotionalAffinityMatrix: branch is "earth" or "wind" or "dark"?Leds.GameEngine.Domain.Combats.Typing.ElementalCombatRules.Matrix:run.EmotionalAffinityMatrix);
        return (battle, mina, ally, enemy, other);
    }
}
