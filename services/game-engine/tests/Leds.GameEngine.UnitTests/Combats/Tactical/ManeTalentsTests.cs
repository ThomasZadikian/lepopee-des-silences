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
    [Fact]
    public void GodsPathHasFiveVisibleChoicesAndRejectsEachSelection()
    {
        var tree=Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.For("character.mane")!;
        tree.Branches[2].Name.Should().Be("Voie des dieux");
        tree.Branches[2].Talents.Should().HaveCount(5);
        var chosen=new List<string>();
        for(int i=0;i<5;i++)
        {
            var locked=tree.Rings[i].Single(n=>n.Family=="Voie des dieux");
            Action tryLocked=()=>tree.ValidateSelection([..chosen,locked.Talent.Key]);
            tryLocked.Should().Throw<Leds.GameEngine.Application.Common.Exceptions.ConflictException>();
            chosen.Add(HizumiLightTalents.Light(i+1));
        }
        tree.ValidateSelection(chosen).Should().NotContain(ManeTalents.Final);
        ManeTalents.Skills(tree.ValidateSelection(chosen)).Should().NotContain(s=>s.Key==ManeTalents.BrotherlyLove);
    }

    [Fact]
    public void RetiredUnionRefundsTheFirstIncompatibleChoiceAndAllLaterRings()
    {
        var xp=new Leds.GameEngine.Application.Progression.JourneyExperience();
        xp.Discover("gods-migration",Leds.GameEngine.Application.Progression.DiscoveryKind.Quest,["mane"],100000);
        var snapshot=xp.Export()!;
        var old=Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.ManeBeforeGods.ValidateSelection(
            [HizumiLightTalents.Light(1),ManeTalents.Node(3,2),HizumiWaterTalents.Water(3),HizumiLightTalents.Light(4),HizumiWaterTalents.Water(5)]).ToArray();
        var legacy=snapshot with {Heroes=[snapshot.Heroes[0] with {Talents=old,Available=snapshot.Heroes[0].Available-5}]};
        var restored=Leds.GameEngine.Application.Progression.JourneyExperience.Restore(legacy);
        var hero=restored.Read("mane");
        hero.Talents.Should().Equal(HizumiLightTalents.Light(1));
        hero.Total.Should().Be(snapshot.Heroes[0].Total);
        hero.Available.Should().Be(snapshot.Heroes[0].Available-1);
        restored.Export()!.Receipts.Should().Equal(snapshot.Receipts);
        var malicious=snapshot with {Heroes=[snapshot.Heroes[0] with {Talents=["mane.gods.1"],Available=snapshot.Heroes[0].Available-1}]};
        Action reject=()=>Leds.GameEngine.Application.Progression.JourneyExperience.Restore(malicious);
        reject.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void WaterTreeOffersWardSerenityAndWaveAndRetiresMiséricorde()
    {
        var tree=Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.For("character.mane")!;
        var keys=tree.ValidateSelection(Enumerable.Range(1,5).Select(i=>$"mane.water.{i}").ToArray());
        var skills=ManeTalents.Skills(keys);
        skills.Should().Contain(s=>s.Key=="skill.mane.water-shield"&&s.BasePower==12&&s.ManaCost==8&&s.Cooldown==1&&s.TargetingType=="SingleAlly");
        skills.Should().Contain(s=>s.Key=="skill.mane.serenity"&&s.ManaCost==17&&s.Cooldown==5);
        skills.Should().Contain(s=>s.Key=="skill.mane.wave"&&s.BasePower==10&&s.ManaCost==17&&s.Cooldown==4);
        skills.Should().NotContain(s=>s.Key==ManeTalents.Pity);
    }

    [Fact]
    public void WaterGuardReflectsOnlyItsAbsorbedContributionAndPersists()
    {
        var (battle,hizumi,ally,enemy,_)=Fight(2,water:true);
        ally.GainGuard(12);
        HizumiWaterTalents.GrantWard(ally,hizumi,20,"Bouclier aqueux");
        ally.ApplyDamage(10);
        ally.Guard.Should().Be(22);
        ally.AqueousGuardConsumedTotal.Should().Be(0);
        ally.ApplyDamage(12);
        ally.Guard.Should().Be(10);
        ally.AqueousGuardConsumedTotal.Should().Be(10);
        HizumiWaterTalents.Ward(ally).Should().Be(10);
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle,battle.RunId.Value),battle.EmotionalAffinityMatrix);
        var holder=restored.Allies.Single(x=>x.Id==ally.Id);
        var attacker=restored.Enemies.Single(x=>x.Id==enemy.Id);
        holder.Guard.Should().Be(10);HizumiWaterTalents.Ward(holder).Should().Be(10);
        attacker.ApplyStatusEffect(CombatStatusEffect.Create("test.water.accuracy","Précision",StatusEffectKind.StatModifier,restored.StatusClockFor(attacker.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        int hp=attacker.CurrentVitality;
        var result=new CombatSkillEffectResolver().Resolve(restored,attacker,TacticalBasicAttack.Descriptor,[holder]);
        int absorbed=(int)holder.AqueousGuardConsumedTotal;
        absorbed.Should().BeGreaterThan(0);
        attacker.CurrentVitality.Should().Be(hp-HizumiWaterTalents.ReflectedDamage(absorbed));
        result.LogEntries.Should().ContainSingle(x=>x.Type=="HizumiGuardReflection");
        HizumiWaterTalents.ReflectedDamage(20).Should().Be(10);
        if(holder.Guard>0)holder.ApplyDamage(holder.Guard);
        long total=holder.AqueousGuardConsumedTotal;
        holder.GainGuard(12);
        holder.ApplyDamage(12);
        holder.AqueousGuardConsumedTotal.Should().Be(total,"ordinary guard must not reflect");
    }

    [Fact]
    public void ShieldAndWaveUseHealingFormulaWithoutRestoringPvAndWaveHitsEnemies()
    {
        var (battle,hizumi,ally,enemy,other)=Fight(2,water:true);
        var resolver=new CombatSkillEffectResolver();
        ally.ApplyVitalityDamage(10);
        var shield=Skill(hizumi,HizumiWaterTalents.Shield);
        var estimate=CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,shield);
        estimate.EstimatedGuard.Should().Be(12);
        resolver.Resolve(battle,hizumi,shield,[ally]);
        ally.Guard.Should().Be(12);ally.CurrentVitality.Should().Be(80);hizumi.Mana.Should().Be(92);
        hizumi.ApplyStatusEffect(CombatStatusEffect.Create("test.water.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(hizumi.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        var wave=Skill(hizumi,HizumiWaterTalents.Wave);
        var targets=SideBattleTargeting.ResolveTargets(battle,hizumi,wave,hizumi.Id.Value);
        int before=enemy.CurrentVitality,otherBefore=other.CurrentVitality;
        resolver.Resolve(battle,hizumi,wave,targets);
        hizumi.Guard.Should().Be(10);ally.Guard.Should().Be(22);
        enemy.CurrentVitality.Should().BeLessThan(before);other.CurrentVitality.Should().BeLessThan(otherBefore);
        hizumi.Mana.Should().Be(75);
        CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,wave).EstimatedGuard.Should().Be(10);
    }

    [Fact]
    public void SerenityAcceleratesThreeFullOwnerTurnsAndPersistsFractionalRecharge()
    {
        var (battle,hizumi,ally,_,_)=Fight(2,water:true);
        var resolver=new CombatSkillEffectResolver();
        var prayer=Skill(hizumi,HizumiLightTalents.Prayer);
        var baseEstimate=CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,prayer);
        var serenity=Skill(hizumi,HizumiWaterTalents.Serenity);
        resolver.Resolve(battle,hizumi,serenity,[hizumi]);
        var empowered=CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,prayer);
        empowered.EstimatedHealing.Should().Be(12);
        empowered.EstimatedDamage.Should().Be((int)Math.Round(baseEstimate.EstimatedDamage!.Value*1.2m,MidpointRounding.AwayFromZero));
        battle.MarkActiveCombatantActed(serenity);
        void RoundToHizumi(TacticalCombat b){do b.AdvanceToNextCombatant();while(b.ActiveCombatantId!=hizumi.Id.Value);}
        RoundToHizumi(battle);
        battle.CooldownProgressOf(hizumi.Id.Value)[serenity.Key].Should().Be(5m);
        RoundToHizumi(battle);
        battle.CooldownProgressOf(hizumi.Id.Value)[serenity.Key].Should().Be(2.6m);
        var restored=TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle,battle.RunId.Value),battle.EmotionalAffinityMatrix);
        restored.CooldownProgressOf(hizumi.Id.Value)[serenity.Key].Should().Be(2.6m);
        RoundToHizumi(restored);
        restored.CooldownProgressOf(hizumi.Id.Value)[serenity.Key].Should().Be(1.04m);
        RoundToHizumi(restored);
        restored.CooldownProgressOf(hizumi.Id.Value)[serenity.Key].Should().Be(.026m);
        restored.Allies.Single(x=>x.Id==hizumi.Id).StatusEffects.Should().NotContain(e=>e.Key==HizumiWaterTalents.FocusKey);
    }

    [Fact]
    public void LightTreeReplacesCompassionWithLightPrayerAndHalo()
    {
        var tree=Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.For("character.mane")!;
        var keys=tree.ValidateSelection(Enumerable.Range(1,5).Select(i=>$"mane.light.{i}").ToArray());
        var skills=ManeTalents.Skills(keys);
        skills.Should().Contain(s=>s.Key=="skill.mane.prayer"&&s.DisplayName=="Prière"&&s.BasePower==10&&s.ManaCost==14&&s.EmotionalRegister=="light"&&s.TargetingType=="AllyOrEnemy");
        skills.Should().Contain(s=>s.Key=="skill.mane.light-halo"&&s.BasePower==8&&s.ManaCost==17&&s.Cooldown==3);
        skills.Should().NotContain(s=>s.Key==ManeTalents.Compassion);
    }

    [Fact]
    public void ResourceGainsRemainObservableEvenWhenTheActorSpentManaInTheSameAction()
    {
        var (battle,mane,_,_,_)=Fight(1);
        mane.SpendMana(20);
        var before=Leds.GameEngine.Application.Runs.TacticalCombat.TacticalImpactRecorder.Capture([mane],combat:battle);
        mane.SpendMana(10);mane.GainMana(8);
        var result=Leds.GameEngine.Application.Runs.TacticalCombat.TacticalImpactRecorder.Diff(before,[mane],combat:battle);
        result.Should().ContainSingle(i=>i.ManaRestored==8);
    }

    [Fact]
    public void PrayerCleansOneChargeAndRecoveryStacksWithoutRefreshing()
    {
        var (battle,hizumi,ally,enemy,_)=Fight(1,light:true);
        var resolver=new CombatSkillEffectResolver();
        ally.ApplyVitalityDamage(50);
        int start=ally.CurrentVitality;
        var clock=battle.StatusClockFor(ally.Id.Value);
        ally.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,clock,enemy.Id.Value));
        ally.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,clock,enemy.Id.Value));
        ally.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Paralysis,clock,enemy.Id.Value));
        var skill=Skill(hizumi,HizumiLightTalents.Prayer);
        var forecast=CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,skill);
        resolver.Resolve(battle,hizumi,skill,[ally]);
        ally.CurrentVitality.Should().BeGreaterThan(start);
        forecast.BaseHealingPower.Should().Be(10);
        ally.StatusEffects.Should().NotContain(e=>e.Key==CampaignStatusCatalog.ParalysisKey);
        CampaignStatusCatalog.Stacks(ally,CampaignStatusCatalog.PoisonKey).Should().Be(2);
        var recovery=ally.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.RecoveryKey);
        recovery.Magnitude.Should().Be(5);recovery.Stacks.Should().Be(1);
        resolver.Resolve(battle,hizumi,skill,[ally]);
        CampaignStatusCatalog.Stacks(ally,CampaignStatusCatalog.PoisonKey).Should().Be(1);
        recovery.Stacks.Should().Be(2);
        recovery.ExpiresAtTick.Should().Be(clock+5*CombatTime.TicksPerTurn);
        recovery.PeekPerTickAmount(ally.MaxVitality).Should().Be(9); // cumulative 10% of 90, preserving shared rounding
        hizumi.Mana.Should().Be(72);
    }

    [Fact]
    public void OffensivePrayerUsesLightAndHaloHealsAndDamagesInOnePaidAction()
    {
        var (battle,hizumi,ally,enemy,other)=Fight(1,light:true);
        var resolver=new CombatSkillEffectResolver();
        hizumi.ApplyStatusEffect(CombatStatusEffect.Create("test.light.accuracy","Précision",StatusEffectKind.StatModifier,battle.StatusClockFor(hizumi.Id.Value),1,magnitude:100,stat:CombatStat.Accuracy,isPermanent:true));
        var prayer=Skill(hizumi,HizumiLightTalents.Prayer);
        HizumiLightTalents.Burns(prayer,.099).Should().BeTrue();
        HizumiLightTalents.Burns(prayer,.10).Should().BeFalse();
        int before=enemy.CurrentVitality;
        resolver.Resolve(battle,hizumi,prayer,[enemy]);
        enemy.CurrentVitality.Should().BeLessThan(before);
        enemy.StatusEffects.Should().NotContain(e=>e.Key==CampaignStatusCatalog.RecoveryKey);
        enemy.StatusEffects.Should().NotContain(e=>e.Key==ManeTalents.CompassionBurn);
        hizumi.ApplyVitalityDamage(50);ally.ApplyVitalityDamage(50);
        int ownBefore=hizumi.CurrentVitality,allyBefore=ally.CurrentVitality,enemyBefore=enemy.CurrentVitality,otherBefore=other.CurrentVitality,pm=hizumi.Mana;
        var halo=Skill(hizumi,HizumiLightTalents.Halo);
        var targets=SideBattleTargeting.ResolveTargets(battle,hizumi,halo,hizumi.Id.Value);
        targets.Should().Contain(hizumi).And.Contain(ally).And.NotContain(enemy);
        resolver.Resolve(battle,hizumi,halo,targets);
        hizumi.Mana.Should().Be(pm-17);
        hizumi.CurrentVitality.Should().BeGreaterThan(ownBefore);ally.CurrentVitality.Should().BeGreaterThan(allyBefore);
        enemy.CurrentVitality.Should().BeLessThan(enemyBefore);other.CurrentVitality.Should().BeLessThan(otherBefore);
        CampaignStatusCatalog.Stacks(ally,CampaignStatusCatalog.RecoveryKey).Should().Be(0);
        var magnitude=CombatSkillEffectResolver.PreviewMagnitude(battle,hizumi,halo);
        magnitude.BasePower.Should().Be(5);magnitude.BaseHealingPower.Should().Be(8);
    }

    [Fact]
    public void EveryMixedManéBuildCanChooseItsOwnMajorAndUnlockJudgement()
    {
        var tree = Leds.GameEngine.Application.Runs.ChangeRunTalents.HeroTalentTrees.LegacyMane;
        var builds = tree.Rings.Aggregate(new List<string[]> { Array.Empty<string>() },
            (prefixes, rank) => prefixes.SelectMany(prefix => rank.Select(slot => prefix.Append(slot.Talent.Key).ToArray())).ToList());
        builds.Should().HaveCount(243);
        foreach (var build in builds)
        {
            tree.ValidateSelection([.. build, ManeTalents.Final]).Should().HaveCount(6);
            ManeTalents.LegacySkills(build[..4]).Select(skill => skill.Key).Should().Equal(ManeTalents.Compassion);
            ManeTalents.LegacySkills([.. build, ManeTalents.Final]).Should().HaveCount(3);
        }
        tree.Heroic.Should().BeNull();
    }

    [Fact]
    public void VengeanceWithoutHealingOverTimeReactsOnceUntilManésNextTurn()
    {
        var (battle, mane, ally, enemy, other) = Fight(1, mixed: [
            ManeTalents.Node(3, 1), ManeTalents.Node(2, 2), ManeTalents.Node(3, 3),
            ManeTalents.Node(2, 5), ManeTalents.Node(1, 4)
        ]);
        var resolver = new CombatSkillEffectResolver();
        resolver.Resolve(battle, mane, Skill(mane, ManeTalents.Vengeance), [mane]);
        ally.GainGuard(30);
        resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [ally]);
        enemy.CurrentVitality.Should().Be(enemy.MaxVitality, "garde seule : pas de riposte");
        ally.ApplyDamage(ally.Guard);
        resolver.Resolve(battle, enemy, TacticalBasicAttack.Descriptor, [ally]);
        enemy.CurrentVitality.Should().Be(enemy.MaxVitality - 3);
        resolver.Resolve(battle, other, TacticalBasicAttack.Descriptor, [ally]);
        other.CurrentVitality.Should().Be(other.MaxVitality, "une riposte par fenêtre de Mané");
        do battle.AdvanceToNextCombatant(); while (battle.ActiveCombatantId != mane.Id.Value);
        resolver.Resolve(battle, other, TacticalBasicAttack.Descriptor, [ally]);
        other.CurrentVitality.Should().Be(other.MaxVitality - 3);
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(3, 6)]
    public void MixedCompassionRespectsTheChosenHealingMode(int firstBranch, int heal)
    {
        var skills = ManeTalents.LegacySkills([
            ManeTalents.Node(firstBranch, 1), ManeTalents.Node(1, 2), ManeTalents.Node(2, 3),
            ManeTalents.Node(2, 4), ManeTalents.Node(2, 5), ManeTalents.Final
        ]);
        skills.Select(skill => skill.Key).Should().Equal(
            ManeTalents.Compassion, ManeTalents.Pity, ManeTalents.Judgement);
        var innate = skills.Single(skill => skill.Key == ManeTalents.Compassion);
        innate.ManaCost.Should().Be(14);
        ManeTalents.ExtraManaForTarget(innate, allyTarget: true).Should().Be(3);
        ManeTalents.ExtraManaForTarget(innate, allyTarget: false).Should().Be(3);
        ManeTalents.CompassionHealingPercent(innate).Should().Be(heal);
        ManeTalents.CompassionAttackMultiplier(innate).Should().Be(1.15m);
        ManeTalents.Description(innate).Should().Contain($"{heal} %").And.Contain("soin calculé");
    }

    [Fact]
    public void CompassionCostAndPreviewDependOnWhichSideIsTargeted()
    {
        var (battle, mane, ally, enemy, _) = Fight(1, mixed: [
            ManeTalents.Node(1, 1), ManeTalents.Node(1, 2), ManeTalents.Node(3, 3),
            ManeTalents.Node(3, 5), ManeTalents.Node(3, 4)
        ]);
        mane.SpendMana(85);
        var compassion = Skill(mane, ManeTalents.Compassion);
        var dto = Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(battle);
        var projected = dto.Allies.Single(unit => unit.Combatant.Id == mane.Id.Value)
            .Combatant.Skills.Single(skill => skill.Key == compassion.Key);
        projected.LegalTargetIds.Should().NotContain(ally.Id.Value,
            "the more expensive ally cast cannot be financed with HP");
        projected.LegalTargetIds.Should().Contain(enemy.Id.Value);
        var previews = projected.TargetPreviews!;
        previews.Should().NotContain(target => target.TargetId == ally.Id.Value);
        previews.Single(target => target.TargetId == enemy.Id.Value).EffectiveManaCost.Should().Be(14);
        previews.Single(target => target.TargetId == enemy.Id.Value).VitalitySacrifice.Should().BeNull();
        new CombatSkillEffectResolver().Resolve(battle, mane, compassion, [enemy]);
        mane.Mana.Should().Be(1);
        mane.CurrentVitality.Should().Be(mane.MaxVitality);
    }

    [Fact]
    public void VengeanceUsesBetterScheduledHealingAndDoesNotConsumeItAfterReload()
    {
        var (battle, mane, ally, enemy, _) = Fight(1);
        var resolver = new CombatSkillEffectResolver();
        var compassion = Skill(mane, ManeTalents.Compassion);
        var vengeance = Skill(mane, ManeTalents.Vengeance);
        ally.ApplyVitalityDamage(50);
        ally.SpendMana(51);

        resolver.Resolve(battle, mane, compassion, [ally]);
        ally.CurrentVitality.Should().Be(58);
        mane.Mana.Should().Be(83);
        ally.Mana.Should().Be(59, "below half mana is sufficient without a pre-existing HoT");
        ManeTalents.ApplyStatus(battle, ally, mane, compassion, "test.mane.strong-hot", "Soin fort",
            StatusEffectKind.HealOverTime, 5, 2);
        resolver.Resolve(battle, mane, vengeance, [mane]);
        mane.Mana.Should().Be(65);

        var restored = TacticalCombatPersistenceMapper.ToDomain(TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            battle.EmotionalAffinityMatrix);
        var restoredAlly = restored.Allies.Single(unit => unit.Id == ally.Id);
        var restoredEnemy = restored.Enemies.Single(unit => unit.Id == enemy.Id);
        var before = restoredEnemy.CurrentVitality;
        resolver.Resolve(restored, restoredEnemy, TacticalBasicAttack.Descriptor, [restoredAlly]);
        (before - restoredEnemy.CurrentVitality).Should().Be(7, "the next healing is two from Compassion plus five from a separate HoT");
        var hot = restoredAlly.StatusEffects.Where(effect => effect.Kind == StatusEffectKind.HealOverTime).ToArray();
        hot.Sum(effect => effect.ConsumeDueTicks(restored.StatusClockFor(restoredAlly.Id.Value) + 5 * CombatTime.TicksPerTurn))
            .Should().Be(19);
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
        ManeTalents.Effect(enemy, ManeTalents.CompassionBurn)!.Magnitude.Should().Be(ManeTalents.Percent(direct, 10));
        ManeTalents.Effect(other, ManeTalents.CompassionBurn)!.Magnitude.Should().Be(ManeTalents.Percent(splash, 10));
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
        (mane.Mana - manaDuringAttempt).Should().Be(-10, "Pitié costs 20 before the 10-mana KO refund");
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
        ally.ApplyVitalityDamage(40);
        resolver.Resolve(battle, mane, compassion, [ally]);
        resolver.Resolve(battle, mane, Skill(mane, ManeTalents.BrotherlyLove), [ally]);
        var healedVitality = ally.CurrentVitality;
        ManeTalents.ApplyStatus(battle, ally, enemy, compassion, "test.mane.incoming-dot", "Dégâts de test",
            StatusEffectKind.DamageOverTime, 20, 1);

        battle.AdvanceToNextCombatant();

        battle.ActiveCombatantId.Should().Be(ally.Id.Value);
        ally.CurrentVitality.Should().Be(healedVitality - 17, "the protections multiply: round(20 × .95 × .90) = 17");
    }

    [Fact]
    public void GroupHealingProtectsAndFocusStaysOnTheChosenTarget()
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
        ally.CurrentVitality.Should().Be(67);
        mane.CurrentVitality.Should().Be(56);
        ally.Mana.Should().Be(70);
        mane.Mana.Should().Be(61);
        ally.EffectiveFocus.Should().Be(25);
        ManeTalents.IncomingDamageMultiplier(ally).Should().Be(.855m);
        ManeTalents.DirectDamageMultiplier(ally, enemy).Should().Be(1.10m);
        ManeTalents.Effect(ally, ManeTalents.JoinedFocus)!.ExpiresAtTick.Should().Be(
            battle.StatusClockFor(ally.Id.Value) + 2 * CombatTime.TicksPerTurn + 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void JudgementRestoresBothResourcesWithoutAnEnemyTargetSelection(bool allyKnockedOut)
    {
        var (battle, mane, ally, enemy, _) = Fight(3, final: true);
        var judgement = Skill(mane, ManeTalents.Judgement);
        mane.ApplyVitalityDamage(50);
        ally.ApplyVitalityDamage(allyKnockedOut ? ally.CurrentVitality : 50);
        mane.SpendMana(50);
        if (!allyKnockedOut) ally.SpendMana(50);
        var allyMana = ally.Mana;

        SideBattleTargeting.LegalCenters(battle, mane, judgement).Should().Equal(mane);
        var targets = SideBattleTargeting.ResolveTargets(battle, mane, judgement, mane.Id.Value);
        targets.Should().Contain(enemy);
        if (allyKnockedOut) targets.Should().NotContain(ally);
        else targets.Should().Contain(ally);
        new CombatSkillEffectResolver().Resolve(battle, mane, judgement, targets);
        mane.Mana.Should().Be(50);
        mane.CurrentVitality.Should().Be(75);
        ally.Mana.Should().Be(allyKnockedOut ? allyMana : 75);
        ally.CurrentVitality.Should().Be(allyKnockedOut ? 0 : 62);
    }

    [Fact]
    public void SursisAndApaisementAreIndependentAndOnlyAffectTheChosenAlly()
    {
        var (battle, mane, ally, enemy, _) = Fight(1, mixed: [
            ManeTalents.Node(3, 1), ManeTalents.Node(1, 2), ManeTalents.Node(3, 3),
            ManeTalents.Node(1, 5), ManeTalents.Node(1, 4)
        ]);
        var compassion = Skill(mane, ManeTalents.Compassion);
        ally.ApplyVitalityDamage(65);
        mane.ApplyVitalityDamage(20);
        new CombatSkillEffectResolver().Resolve(battle, mane, compassion, [ally]);
        ally.CurrentVitality.Should().Be(30);
        mane.CurrentVitality.Should().Be(86);
        ally.Guard.Should().Be(5);
        mane.Guard.Should().Be(0);
        ManeTalents.Effect(mane, ManeTalents.CompassionRegeneration).Should().BeNull();
        ManeTalents.Effect(ally, ManeTalents.Soothing).Should().NotBeNull();
        ManeTalents.ApplyStatus(battle, ally, enemy, compassion, "test.apaisement.dot", "Venin",
            StatusEffectKind.DamageOverTime, 20, 2);
        battle.AdvanceToNextCombatant();
        ManeTalents.Effect(ally, ManeTalents.Soothing).Should().BeNull();
        ally.CurrentVitality.Should().Be(21, "plus un soin périodique, puis 15 dégâts dont 5 sur la garde");
        do battle.AdvanceToNextCombatant(); while (battle.ActiveCombatantId != ally.Id.Value);
        ally.CurrentVitality.Should().Be(2, "le second DoT inflige ses 20 dégâts");
    }

    [Fact]
    public void MercyTriggersOnDirectCompassionKnockoutButNotOnOtherAllies()
    {
        var (battle, mane, ally, enemy, _) = Fight(2);
        ally.ApplyVitalityDamage(50);
        mane.ApplyVitalityDamage(15);
        enemy.ApplyVitalityDamage(enemy.CurrentVitality - 1);
        Landed(battle, mane, Skill(mane, ManeTalents.Compassion), enemy);
        enemy.IsDefeated.Should().BeTrue();
        ally.CurrentVitality.Should().Be(44);
        mane.CurrentVitality.Should().Be(85);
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
        int branch, bool final = false, string[]? mixed = null,bool light=false,bool water=false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var path = mixed ?? Path(branch, 5);
        var mane = Combatant.Create(CombatantId.New(), "ally.mane", "Mané", CombatantSide.Player,
            "GlassCannon", 100, 100, 0, 0, 100, 0, water?ManeTalents.Skills(Enumerable.Range(1,5).Select(HizumiWaterTalents.Water).ToArray()):light?ManeTalents.Skills(Enumerable.Range(1,5).Select(HizumiLightTalents.Light).ToArray()):ManeTalents.LegacySkills(final ? [.. path, ManeTalents.Final] : path),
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
            DateTime.UnixEpoch, emotionalAffinityMatrix: light||water?Leds.GameEngine.Domain.Combats.Typing.ElementalCombatRules.Matrix:run.EmotionalAffinityMatrix);
        return (battle, mane, ally, enemy, other);
    }
}
