using Leds.GameEngine.Application.Combats.Tactical;
using Leds.SharedBuildingBlocks.Time;
using Moq;
using FluentAssertions;
using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Progression;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common.Factories;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Typing;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class SatyrFlameTests
{
    [Fact]
    public void SatyrTreeHasNewInnateAndValidatedFireBranch()
    {
        var tree = HeroTalentTrees.For("character.thomas")!;
        tree.Innate.Name.Should().Be("Souffle de mana");
        tree.Branches[0].Name.Should().Be("Maîtrise des flammes");
        tree.Branches[0].Talents.Select(n => n.Name).Should().Equal("Brûlure", "Absorption des flammes",
            "Embrasement", "Souffle de flamme", "Embrasement supérieur");
    }

    [Fact]
    public void SatyrSecondBranchHasFiveValidatedLightningTalents()
    {
        var tree=HeroTalentTrees.For("character.thomas")!;
        tree.Branches[1].Name.Should().Be("Maîtrise de la foudre");
        tree.Branches[1].Talents.Select(n=>n.Name).Should().Equal("Foudre","Friction","Paralysie","Souffle de foudre","Éclair");
    }

    [Fact]
    public void ExistingPoisonUsesEarthResistanceAtEachTick()
    {
        var target = Combatant.Create(CombatantId.New(), AnnexEnemySkills.Porcelain, "Porcelaire",
            CombatantSide.Enemy, "Fighter", maxVitality: 400, currentVitality: 400, guard:0, baseGuard:0, mana:0, charge:0);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison, 0));
        target.PeekStatusPerTickAmount(target.StatusEffects.Single()).Should().Be(21);
        target.TickStatusEffects(CombatTime.TicksPerTurn);
        target.CurrentVitality.Should().Be(379);
    }

    [Fact]
    public void EmbrasementStacksDamageAndAttackPenaltyWithoutRefreshingAndUsesWeaknessBeforeRounding()
    {
        var target = Combatant.Create(CombatantId.New(), AnnexEnemySkills.Mue, "Mue",
            CombatantSide.Enemy, "Fighter", maxVitality: 400, currentVitality:400, guard:0, baseGuard:0, mana:0, charge:0,
            attackPower:100);
        int turn=CombatTime.TicksPerTurn;
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Burning,0));
        target.PeekStatusPerTickAmount(target.StatusEffects.Single()).Should().Be(42);
        target.EffectiveAttackPower.Should().Be(95);
        target.TickStatusEffects(turn);
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Burning,turn));
        target.PeekStatusPerTickAmount(target.StatusEffects.Single()).Should().Be(84);
        target.EffectiveAttackPower.Should().Be(90);
        target.StatusEffects.Single().ExpiresAtTick.Should().Be(5*turn);
        target.TickStatusEffects(turn*2);
        target.CurrentVitality.Should().Be(274);
        target.TickStatusEffects(turn*5);
        target.StatusEffects.Should().BeEmpty();
        target.EffectiveAttackPower.Should().Be(100);
    }

    [Fact]
    public void ManaBreathTargetsOnlyLivingEnemiesAndRemainsNeutralWithWarmUpgrade()
    {
        var (battle,satyr,ally,enemy,other)=Fight();
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath);
        skill.BasePower.Should().Be(10);
        skill.ManaCost.Should().Be(12);
        ElementalCombatRules.SkillElement(skill).Should().Be(EmotionalType.Neutral);
        var targets=SideBattleTargeting.ResolveTargets(battle,satyr,skill,satyr.Id.Value);
        targets.Should().BeEquivalentTo([enemy,other]);
        new CombatSkillEffectResolver().Resolve(battle,satyr,skill,targets);
        satyr.Mana.Should().Be(88);
        ally.CurrentVitality.Should().Be(ally.MaxVitality);
        satyr.CurrentVitality.Should().Be(50);
        foreach(var target in targets)target.CurrentVitality.Should().BeLessThan(target.MaxVitality);
        SatyrTalents.AppliesBurn(satyr,skill,.099).Should().BeTrue();
        SatyrTalents.AppliesBurn(satyr,skill,.10).Should().BeFalse();
    }

    [Fact]
    public void HorizonProjectedTargetsRetainProtocolCenterAndExposeExactRecipients()
    {
        var (battle,satyr,ally,enemy,other)=Fight(ice:true);
        var before=battle.InitiativeOrder.ToArray();var active=battle.ActiveCombatantId;var mana=satyr.Mana;
        var dto=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(battle);
        var skills=dto.Allies.Single(u=>u.Combatant.Id==satyr.Id.Value).Combatant.Skills;
        foreach(var key in new[]{SatyrTalents.ManaBreath,SatyrTalents.IceTerrain})
        {
            var skill=skills.Single(s=>s.Key==key);
            skill.LegalTargetIds.Should().Equal(satyr.Id.Value);
            skill.AffectedTargetsByCenter![satyr.Id.Value].Should().BeEquivalentTo(new[]{enemy.Id.Value,other.Id.Value});
        }
        var self=skills.Single(s=>s.Key==SatyrTalents.FrostArmor);
        self.LegalTargetIds.Should().Equal(satyr.Id.Value);self.AffectedTargetsByCenter![satyr.Id.Value].Should().Equal(satyr.Id.Value);
        dto.NextInitiativeOrder.Should().Equal(battle.PreviewInitiativeOrder());
        battle.InitiativeOrder.Should().Equal(before);battle.ActiveCombatantId.Should().Be(active);satyr.Mana.Should().Be(mana);
        other.ApplyVitalityDamage(other.CurrentVitality);
        battle.PreviewInitiativeOrder().Should().NotContain(other.Id.Value);
        var after=Leds.GameEngine.Application.Combats.Dtos.TacticalCombatRuntimeDto.FromDomain(battle);
        after.Allies.Single(u=>u.Combatant.Id==satyr.Id.Value).Combatant.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath).AffectedTargetsByCenter![satyr.Id.Value].Should().Equal(enemy.Id.Value);
    }

    [Fact]
    public void BurnAppliesAnActualStatusAndFireAbsorptionHealsWithoutConsumingGuard()
    {
        var (battle,satyr,ally,enemy,_)=Fight();
        var resolver=new CombatSkillEffectResolver();
        var burn=satyr.Skills.Single(s=>s.Key==SatyrTalents.Burn);
        resolver.Resolve(battle,satyr,burn,[enemy]);
        enemy.StatusEffects.Should().ContainSingle(e=>e.Key==CampaignStatusCatalog.BurningKey);
        SatyrTalents.OutgoingMultiplier(satyr,enemy).Should().Be(1.10m);
        SatyrTalents.OutgoingMultiplier(ally,enemy).Should().Be(1m);
        satyr.GainGuard(8);
        var guard=satyr.Guard;
        var fire=CombatantSkill.Create("skill.test.fire","Flamme","Damage","SingleEnemy","Damage",
            0,0,20,category:"Magic",emotionalRegister:"Fire");
        var result=resolver.Resolve(battle,enemy,fire,[satyr]);
        satyr.CurrentVitality.Should().BeGreaterThan(50);
        satyr.Guard.Should().Be(guard);
        result.LogEntries.Should().Contain(e=>e.Type=="FireAbsorbed");
    }

    [Fact]
    public void HistoricalSatyrTalentPointsAreRefundedWithXpAndReceiptsIntact()
    {
        var initial=new JourneySnapshot(1,[new("character.thomas",3000,2,0,0,
            [ThomasTalents.Node(1,1),ThomasTalents.Node(2,2)])],["find/old"]);
        var restored=JourneyExperience.Restore(initial);
        restored.Read("thomas").Total.Should().Be(3000);
        restored.Read("thomas").Available.Should().Be(2);
        restored.Read("thomas").Talents.Should().BeEmpty();
        restored.HasDiscovery("old").Should().BeTrue();
    }

    [Fact]
    public void MixedBranchesRespectRingFourAlternativesAndNeutralManaBreath()
    {
        var tree=HeroTalentTrees.For("character.thomas")!;
        tree.Rings[3].Select(slot=>slot.Talent.Key).Should().BeEquivalentTo([SatyrTalents.Fire(4),SatyrTalents.Thunder(4),SatyrTalents.Ice(4)]);
        string[] mixed=[SatyrTalents.Thunder(1),SatyrTalents.Thunder(2),SatyrTalents.Fire(3),SatyrTalents.Thunder(4)];
        // Fire 3 has an explicit Brûlure prerequisite; valid mixed builds retain one choice per ring.
        FluentActions.Invoking(()=>tree.ValidateSelection(mixed)).Should().Throw<Leds.GameEngine.Application.Common.Exceptions.ConflictException>();
        mixed=[SatyrTalents.Thunder(1),SatyrTalents.Fire(2),SatyrTalents.Thunder(3),SatyrTalents.Thunder(4)];
        tree.ValidateSelection(mixed).Should().Equal(mixed);
        var kit=SatyrTalents.Skills(mixed);
        kit.Single(s=>s.Key==SatyrTalents.ManaBreath).BasePower.Should().Be(10);
        ElementalCombatRules.SkillElement(kit.Single(s=>s.Key==SatyrTalents.ManaBreath)).Should().Be(EmotionalType.Neutral);
        kit.Single(s=>s.Key==SatyrTalents.Lightning).BasePower.Should().Be(12);
    }

    [Fact]
    public void FrictionCountsHitsIncludingGuardAndIsSpentByLightningNotNeutralBreath()
    {
        var (battle,satyr,_,enemy,other)=Fight(thunder:true);
        var resolver=new CombatSkillEffectResolver();
        satyr.GainGuard(80);
        var strike=CombatantSkill.Create("skill.test.hit","Frappe","Damage","SingleEnemy","Damage",
            0,0,6,category:"Magic",emotionalRegister:"Neutral");
        for(int i=0;i<7;i++)resolver.Resolve(battle,enemy,strike,[satyr]);
        SatyrTalents.FrictionStacks(satyr).Should().Be(7);
        var breath=satyr.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath);
        var lightning=satyr.Skills.Single(s=>s.Key==SatyrTalents.Lightning);
        SatyrTalents.FrictionMultiplier(satyr,breath).Should().Be(1m);
        SatyrTalents.FrictionMultiplier(satyr,lightning).Should().Be(1.14m);
        resolver.Resolve(battle,satyr,breath,[enemy,other]);
        SatyrTalents.FrictionStacks(satyr).Should().Be(7);
        resolver.Resolve(battle,satyr,lightning,[enemy]);
        SatyrTalents.FrictionStacks(satyr).Should().Be(0);
    }

    [Fact]
    public void SecondLightningConsumesMarkExactlyOnceAndNeutralBreathDoesNotTriggerIt()
    {
        var (battle,satyr,_,enemy,_)=Fight(thunder:true);
        var resolver=new CombatSkillEffectResolver();
        var lightning=satyr.Skills.Single(s=>s.Key==SatyrTalents.Lightning);
        var breath=satyr.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath);
        var first=resolver.Resolve(battle,satyr,lightning,[enemy]);
        enemy.StatusEffects.Should().ContainSingle(e=>e.Key==SatyrTalents.LightningMark);
        first.LogEntries.Should().NotContain(e=>e.Type=="LightningMarkConsumed");
        var expiry=enemy.StatusEffects.Single(e=>e.Key==SatyrTalents.LightningMark).ExpiresAtTick;
        resolver.Resolve(battle,satyr,breath,[enemy]);
        enemy.StatusEffects.Single(e=>e.Key==SatyrTalents.LightningMark).ExpiresAtTick.Should().Be(expiry);
        var result=resolver.Resolve(battle,satyr,lightning,[enemy]);
        result.LogEntries.Should().ContainSingle(e=>e.Type=="LightningMarkConsumed");
        enemy.StatusEffects.Should().NotContain(e=>e.Key==SatyrTalents.LightningMark);
        result.LogEntries.Should().Contain(e=>e.SkillKey==SatyrTalents.LightningDischarge);
        SatyrTalents.DischargeSkill().BasePower.Should().Be(4);
        ElementalCombatRules.SkillElement(SatyrTalents.DischargeSkill()).Should().Be(EmotionalType.Lightning);
        resolver.Resolve(battle,satyr,lightning,[enemy]);
        enemy.StatusEffects.Should().ContainSingle(e=>e.Key==SatyrTalents.LightningMark);
    }

    [Fact]
    public void ParalysisRollsArePerTargetAndBlockExactlyOneActivation()
    {
        var (battle,satyr,_,enemy,other)=Fight(thunder:true);
        var lightning=satyr.Skills.Single(s=>s.Key==SatyrTalents.Lightning);
        var breath=satyr.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath);
        SatyrTalents.AppliesParalysis(satyr,lightning,.099).Should().BeTrue();
        SatyrTalents.AppliesParalysis(satyr,lightning,.10).Should().BeFalse();
        SatyrTalents.AppliesParalysis(satyr,breath,.049).Should().BeTrue();
        SatyrTalents.AppliesParalysis(satyr,breath,.05).Should().BeFalse();
        SatyrTalents.Paralyze(battle,enemy,satyr,lightning);
        var expiry=enemy.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.ParalysisKey).ExpiresAtTick;
        SatyrTalents.Paralyze(battle,enemy,satyr,lightning);
        enemy.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.ParalysisKey).ExpiresAtTick.Should().Be(expiry);
        other.IsStunned.Should().BeFalse();
        // Advance the actual turn machinery; the paralyzed enemy must not become active the first time.
        for(int i=0;i<12&&enemy.IsStunned;i++)
        {
            battle.AdvanceToNextCombatant();
            battle.ActiveCombatantId.Should().NotBe(enemy.Id.Value);
        }
        enemy.IsStunned.Should().BeFalse();
        for(int i=0;i<12&&battle.ActiveCombatantId!=enemy.Id.Value;i++)battle.AdvanceToNextCombatant();
        battle.ActiveCombatantId.Should().Be(enemy.Id.Value);
    }

    [Fact]
    public void IceBranchHasFiveValidatedTalentsAndPreservesSlow()
    {
        var tree=HeroTalentTrees.For("character.thomas")!;
        tree.Branches[2].Talents.Select(n=>n.Name).Should().Equal("Stalactite","Terrain de glace","Armure de givre","Souffle de givre","Colosse de glace");
        CampaignStatusCatalog.Slow.Magnitude.Should().Be(-30);
        var kit=SatyrTalents.Skills(Enumerable.Range(1,5).Select(i=>$"satyr.ice.{i}").ToArray());
        kit.Single(s=>s.Key=="skill.satyr.stalactite").BasePower.Should().Be(14);
        kit.Single(s=>s.Key=="skill.satyr.ice-terrain").Cooldown.Should().Be(3);
        kit.Single(s=>s.Key=="skill.satyr.frost-armor").ManaCost.Should().Be(5);
        kit.Single(s=>s.Key=="skill.satyr.ice-colossus").Cooldown.Should().Be(2);
        kit.Single(s=>s.Key==SatyrTalents.ManaBreath).BasePower.Should().Be(10);
    }

    [Fact]
    public void StalactiteRemainsSuspendedUntilNextCasterTurnThenFallsOnlyOnce()
    {
        var (battle,satyr,_,enemy,other)=Fight(ice:true);
        var resolver=new CombatSkillEffectResolver();
        satyr.ApplyHeal(50);
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.Stalactite);
        resolver.Resolve(battle,satyr,skill,[enemy]);
        satyr.Mana.Should().Be(92);
        enemy.CurrentVitality.Should().Be(400);
        enemy.StatusEffects.Should().ContainSingle(e=>e.Key==SatyrTalents.SuspendedIce);
        var events=new List<Leds.GameEngine.Application.Combats.Dtos.TacticalCombatEventDto>();
        var driver=new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]);
        events.AddRange(driver.PlayWhileEnemyHasInitiative(battle).Events);
        events.Should().BeEmpty();
        for(int i=0;i<8;i++){battle.AdvanceToNextCombatant();events.AddRange(driver.PlayWhileEnemyHasInitiative(battle).Events);if(events.Any(e=>e.SkillKey==SatyrTalents.StalactiteFall))break;}
        enemy.CurrentVitality.Should().BeLessThan(400);
        other.CurrentVitality.Should().Be(400);
        events.Should().ContainSingle(e=>e.SkillKey==SatyrTalents.StalactiteFall);
        enemy.StatusEffects.Should().NotContain(e=>e.Key==SatyrTalents.SuspendedIce);
        events.AddRange(driver.PlayWhileEnemyHasInitiative(battle).Events);
        events.Should().ContainSingle(e=>e.SkillKey==SatyrTalents.StalactiteFall);
    }

    [Fact]
    public void FrostGroundUsesSharedSlowAndNeutralBreathOnlyBoostsSlowedTargets()
    {
        var (battle,satyr,ally,enemy,other)=Fight(ice:true);
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.IceTerrain);
        var breath=satyr.Skills.Single(s=>s.Key==SatyrTalents.ManaBreath);
        var targets=SideBattleTargeting.ResolveTargets(battle,satyr,skill,satyr.Id.Value);
        targets.Should().BeEquivalentTo([enemy,other]);
        new CombatSkillEffectResolver().Resolve(battle,satyr,skill,targets);
        satyr.Mana.Should().Be(93);
        foreach(var foe in targets)foe.StatusEffects.Single(e=>e.Key==CampaignStatusCatalog.SlowKey).Magnitude.Should().Be(-30);
        ally.StatusEffects.Should().BeEmpty();
        SatyrTalents.IceBreathMultiplier(satyr,breath,enemy).Should().Be(1.10m);
        other.DispelOneStatusStack(e=>e.Key==CampaignStatusCatalog.SlowKey);
        SatyrTalents.IceBreathMultiplier(satyr,breath,other).Should().Be(1m);
        ElementalCombatRules.SkillElement(breath).Should().Be(EmotionalType.Neutral);
    }

    [Fact]
    public void FrostArmorGivesBothDefensesAndChargesManaForFiveActivations()
    {
        var (battle,satyr,_,_,_)=Fight(ice:true);
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.FrostArmor);
        new CombatSkillEffectResolver().Resolve(battle,satyr,skill,[satyr]);
        satyr.Mana.Should().Be(95);
        SatyrTalents.ArmorDefensePercent(satyr).Should().Be(5);
        var clock=battle.StatusClockFor(satyr.Id.Value);
        for(int i=0;i<40&&battle.StatusClockFor(satyr.Id.Value)<clock+5*CombatTime.TicksPerTurn;i++)
            battle.AdvanceToNextCombatant();
        satyr.StatusEffects.Should().Contain(e=>e.Key==SatyrTalents.FrostArmorStatus);
        satyr.Mana.Should().Be(99); // caps at 100 after regeneration, then pays 1 PM
        battle.AdvanceToNextCombatant();
        SatyrTalents.ArmorDefensePercent(satyr).Should().Be(0);
    }

    [Fact]
    public void ColossusConsumesExactlyOnePlatePerDamageAndReleasesHalfActualDamageAcrossLivingEnemies()
    {
        var (battle,satyr,ally,enemy,other)=Fight(ice:true);
        satyr.ApplyHeal(50);
        var resolver=new CombatSkillEffectResolver();
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.IceColossus);
        resolver.Resolve(battle,satyr,skill,[satyr]);
        battle.RankOf(satyr).Should().Be(SideBattleRank.Front);
        var strike=CombatantSkill.Create("skill.test.focus","Frappe","Damage","SingleEnemy","Damage",0,0,10,category:"Magic",emotionalRegister:"Neutral");
        SideBattleTargeting.LegalCenters(battle,enemy,strike).Should().Equal(satyr);
        var expiry=satyr.StatusEffects.Single(e=>e.Key==SatyrTalents.ColossusStatus).ExpiresAtTick;
        for(int i=0;i<5;i++)
        {
            satyr.PreviewIncomingProtectionDamage(20).Should().Be(5+3*i);
            satyr.ApplyDamage(20);
            SatyrTalents.ColossusCharges(satyr).Should().Be(4-i);
            if(i<4)satyr.StatusEffects.Single(e=>e.Key==SatyrTalents.ColossusStatus).ExpiresAtTick.Should().Be(expiry);
        }
        satyr.CurrentVitality.Should().Be(45);
        SatyrTalents.Attracts(satyr).Should().BeTrue();
        var events=new List<Leds.GameEngine.Application.Combats.Dtos.TacticalCombatEventDto>();
        var driver=new TacticalEnemyTurnDriver(resolver,Mock.Of<IClock>(),[]);
        events.AddRange(driver.PlayWhileEnemyHasInitiative(battle).Events);
        enemy.CurrentVitality.Should().Be(386);
        other.CurrentVitality.Should().Be(386);
        events.Should().ContainSingle(e=>e.SkillKey==SatyrTalents.IceBurst);
        events.AddRange(driver.PlayWhileEnemyHasInitiative(battle).Events);
        events.Should().ContainSingle(e=>e.SkillKey==SatyrTalents.IceBurst);
    }

    [Fact]
    public void ColossusExpiresWithoutBurstAndCooldownCountsCompleteOwnerTurns()
    {
        var (battle,satyr,_,enemy,_)=Fight(ice:true);
        var resolver=new CombatSkillEffectResolver();
        var skill=satyr.Skills.Single(s=>s.Key==SatyrTalents.IceColossus);
        var initialClock=battle.StatusClockFor(satyr.Id.Value);
        resolver.Resolve(battle,satyr,skill,[satyr]);
        battle.ActiveCombatantId.Should().Be(satyr.Id.Value);
        battle.MarkActiveCombatantActed(skill);
        satyr.GainGuard(10);satyr.ApplyDamage(20);
        SatyrTalents.ColossusCharges(satyr).Should().Be(4);
        satyr.StatusEffects.Single(e=>e.Key==SatyrTalents.ColossusStatus).Magnitude.Should().Be(5);
        for(int i=0;i<30&&battle.StatusClockFor(satyr.Id.Value)<initialClock+2*CombatTime.TicksPerTurn;i++)
            battle.AdvanceToNextCombatant();
        SatyrTalents.Attracts(satyr).Should().BeTrue();
        battle.AdvanceToNextCombatant();
        SatyrTalents.Attracts(satyr).Should().BeFalse();
        SatyrTalents.ColossusCharges(satyr).Should().Be(0);
        battle.RemainingCooldown(satyr.Id.Value,skill.Key).Should().Be(0);
        satyr.StatusEffects.Should().NotContain(e=>e.Key==SatyrTalents.PendingIceBurst);
        enemy.CurrentVitality.Should().Be(400);
    }

    private static (TacticalCombat Battle,Combatant Satyr,Combatant Ally,Combatant Enemy,Combatant Other) Fight(bool thunder=false,bool ice=false)
    {
        var run=TestGameEngineFactory.CreateRun();
        var satyr=Combatant.Create(CombatantId.New(),"ally.satyr","Satyr",CombatantSide.Player,"Support",
            100,50,0,0,100,0,SatyrTalents.Skills(Enumerable.Range(1,5).Select(rank=>ice?SatyrTalents.Ice(rank):thunder?SatyrTalents.Thunder(rank):SatyrTalents.Fire(rank)).ToArray()),
            attackPower:15,defense:10,speed:30,maxMana:100,magicAttack:20,sourceDefinitionKey:"character.thomas");
        var ally=Combatant.CreateAlly("ally.peer","Mina","Fighter",100);
        var enemy=Combatant.CreateEnemy(AnnexEnemySkills.Mue,"Mue","Guard",400,speed:10,magicAttack:15);
        var other=Combatant.CreateEnemy(AnnexEnemySkills.Porcelain,"Porcelaire","Guard",400,speed:8);
        foreach(var actor in new[]{satyr,ally,enemy,other})actor.ApplyEquipmentCombatModifiers(100,0,0);
        var room=run.CurrentRoom;
        var battle=TacticalCombat.Create(CombatId.New(),run.Id,room.Id,room.Nodes.First().Id,
            [(satyr,new(SideBattleRank.Middle,0)),(ally,new(SideBattleRank.Front,1))],
            [(enemy,new(SideBattleRank.Front,0)),(other,new(SideBattleRank.Back,1))],DateTime.UnixEpoch,
            emotionalAffinityMatrix:ElementalCombatRules.Matrix);
        return (battle,satyr,ally,enemy,other);
    }
}
