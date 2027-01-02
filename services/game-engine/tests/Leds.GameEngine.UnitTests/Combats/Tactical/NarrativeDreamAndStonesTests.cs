using FluentAssertions;
using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats.Typing;
using Leds.GameEngine.Domain.Common;
using Leds.GameEngine.Domain.Nodes;
using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats.Tactical;

public sealed class NarrativeDreamAndStonesTests
{
    [Fact]
    public void EyeUsesAuthoredFinalStatsExactlyAndTheScriptedGazeDoesNotKillMina()
    {
        var eye = MinaDreamEye.Create();
        eye.MaxVitality.Should().Be(8500);
        eye.Mana.Should().Be(2200);
        eye.Guard.Should().Be(75);
        eye.BaseStatSnapshot.AttackPower.Should().Be(145);
        eye.BaseStatSnapshot.Defense.Should().Be(100);
        eye.BaseStatSnapshot.MagicAttack.Should().Be(175);
        eye.BaseStatSnapshot.MagicDefense.Should().Be(135);
        eye.BaseStatSnapshot.Speed.Should().Be(140);
        eye.BaseStatSnapshot.Focus.Should().Be(5);
        eye.Rarity.Should().Be("Legendary");
        eye.NaturalEmotionalType.Should().Be(EmotionalType.Silence);
        var gaze = eye.Skills.Single();
        gaze.Key.Should().Be(MinaDreamEye.GazeKey);
        gaze.ManaCost.Should().Be(0);
        gaze.Cooldown.Should().Be(6);
        gaze.Category.Should().Be("Magic");

        var mina = Hero("character.mina");
        var battle = Fight([mina], [eye]);
        battle.ActiveCombatantId.Should().Be(eye.Id.Value);
        battle.StageMinaDreamRank(mina, SideBattleRank.Back);
        battle.StageMinaDreamRank(eye, SideBattleRank.Front);
        battle.RankOf(mina).Should().Be(SideBattleRank.Back);
        battle.RankOf(eye).Should().Be(SideBattleRank.Front);
        battle.TurnStateOf(mina.Id.Value).HasActed.Should().BeFalse();
        battle.TurnStateOf(eye.Id.Value).HasActed.Should().BeFalse();
        battle.ResolveMinaDreamGaze();
        battle.Status.Should().Be(CombatStatus.ScriptedDefeat);
        battle.ActiveCombatantId.Should().BeNull();
        mina.CurrentVitality.Should().Be(100);
        mina.IsStunned.Should().BeTrue();
        mina.StatusEffects.Should().ContainSingle(e => e.Key == MinaDreamEye.Illusion).Which.IsPermanent.Should().BeTrue();
        eye.Mana.Should().Be(2200);
        battle.RemainingCooldown(eye.Id.Value, gaze.Key).Should().Be(6);
        var view = TacticalCombatRuntimeDto.FromDomain(battle);
        view.Status.Should().Be("ScriptedDefeat");
        view.Allies.Single().Combatant.StatusEffects.Single(e => e.Key == MinaDreamEye.Illusion).IsPermanent.Should().BeTrue();
        Action after = battle.ResolveMinaDreamGaze;
        after.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void NarrativeMovementAndGazeAreRejectedOutsideTheOneToOneDream(
        bool extraAlly, bool wrongHero, bool wrongEnemy)
    {
        var hero = Hero(wrongHero ? "character.player.self" : "character.mina");
        var enemy = wrongEnemy ? Combatant.CreateEnemy("enemy.ordinary", "Ordinaire", "Guard", 100) : MinaDreamEye.Create();
        var battle = Fight(extraAlly ? [hero, Hero("character.thomas")] : [hero], [enemy]);
        Action stage = () => battle.StageMinaDreamRank(hero, SideBattleRank.Front);
        Action gaze = battle.ResolveMinaDreamGaze;
        stage.Should().Throw<DomainException>().WithMessage("*réservée*");
        gaze.Should().Throw<DomainException>().WithMessage("*réservée*");
        battle.Status.Should().Be(CombatStatus.Active);
    }

    [Fact]
    public void DreamRankMovesMustBeAdjacentAndOnlyTheEyeCanCastOnItsOwnActivation()
    {
        var mina = Hero("character.mina", 200);
        var eye = MinaDreamEye.Create();
        var battle = Fight([mina], [eye]);
        battle.ActiveCombatantId.Should().Be(mina.Id.Value);
        Action earlyCast = battle.ResolveMinaDreamGaze;
        earlyCast.Should().Throw<DomainException>().WithMessage("*venir de l’Œil*");
        Action absentActor = () => battle.StageMinaDreamRank(Hero("other"), SideBattleRank.Front);
        absentActor.Should().Throw<DomainException>();
        Action same = () => battle.StageMinaDreamRank(mina, SideBattleRank.Middle);
        same.Should().Throw<DomainException>();
        battle.StageMinaDreamRank(mina, SideBattleRank.Front);
        Action twoRanks = () => battle.StageMinaDreamRank(mina, SideBattleRank.Back);
        twoRanks.Should().Throw<DomainException>();
        battle.RankOf(mina).Should().Be(SideBattleRank.Front);
        battle.AdvanceToNextCombatant();
        battle.ResolveMinaDreamGaze();
        battle.Status.Should().Be(CombatStatus.ScriptedDefeat);
        var completed = Fight([Hero("character.mina")], [MinaDreamEye.Create()]);
        completed.ResolveMinaDreamGaze();
        completed.LegalTelekinesisDirections(completed.Enemies.Single()).Should().BeEmpty();
    }

    [Fact]
    public void TheDreamDoesNotAllowAdditionalEnemiesEvenIfTheFirstIsTheEye()
    {
        var mina = Hero("character.mina");
        var battle = Fight([mina], [MinaDreamEye.Create(), Combatant.CreateEnemy("enemy.other", "Autre", "Guard", 100)]);
        Action gaze = battle.ResolveMinaDreamGaze;
        gaze.Should().Throw<DomainException>().WithMessage("*réservée*");
    }

    [Fact]
    public void StonesHaveSeparateCombatContractsAndTheGreenStoneHealsTheWholeParty()
    {
        var red = EngravedStones.CreateRed();
        var blue = EngravedStones.CreateBlue();
        var green = EngravedStones.CreateGreen();
        red.EffectAmount.Should().Be(10);
        blue.EffectAmount.Should().Be(5);
        green.EffectAmount.Should().Be(EngravedStones.GreenAmount);
        red.Rarity.Should().Be(RunItemRarity.Common);
        blue.Rarity.Should().Be(RunItemRarity.Common);
        green.Rarity.Should().Be(RunItemRarity.Common);
        red.IsUsableInCombat.Should().BeTrue();
        red.IsUsableOutsideCombat.Should().BeFalse();
        blue.IsUsableOutsideCombat.Should().BeFalse();
        green.IsUsableOutsideCombat.Should().BeTrue();
        green.BattleTargetingType.Should().Be("AllAllies");
        EngravedStones.EffectLabel(red).Should().Be(EngravedStones.RedEffect);
        EngravedStones.EffectLabel(blue).Should().Be(EngravedStones.BlueEffect);
        EngravedStones.EffectLabel(green).Should().Be(EngravedStones.GreenEffect);
        EngravedStones.EffectLabel(RunItem.Create("item.other", "Autre", "Autre", RunItemType.Consumable, default, 1, RunItemEffectType.None, 0)).Should().BeNull();
    }

    [Fact]
    public void RedAndBlueStonesRefreshInsteadOfStackingAndExpireAfterRecipientTurns()
    {
        var actor = Hero("character.player.self", 40);
        var target = Hero("character.mina", 30);
        var enemy = Combatant.CreateEnemy("enemy.other", "Autre", "Guard", 100);
        var battle = Fight([actor, target], [enemy]);
        var red = EngravedStones.CreateRed();
        var blue = EngravedStones.CreateBlue();
        EngravedStones.Apply(battle, actor, target, red);
        EngravedStones.Apply(battle, actor, target, blue);
        EngravedStones.Apply(battle, actor, target, red);
        EngravedStones.Apply(battle, actor, target, blue);
        var effect = target.StatusEffects.Should().ContainSingle(x => x.Key == EngravedStones.RedStatus).Which;
        effect.Magnitude.Should().Be(10);
        effect.IsMagnitudePercentOfBaseStat.Should().BeTrue();
        effect.Stacks.Should().Be(1);
        target.EffectiveAttackPower.Should().Be(22);
        var protection = target.StatusEffects.Should().ContainSingle(x => x.Key == EngravedStones.BlueStatus).Which;
        protection.Stat.Should().Be(CombatStat.MagicDamageReduction);
        protection.Magnitude.Should().Be(5);
        protection.Stacks.Should().Be(1);
        var dto = TacticalCombatRuntimeDto.FromDomain(battle).Allies.Single(c => c.Combatant.Id == target.Id.Value);
        dto.Combatant.StatusEffects.Single(x => x.Key == EngravedStones.RedStatus).TicksRemaining.Should().Be(3 * CombatTime.TicksPerTurn);
        TestTacticalCombatHelper.AdvanceRounds(battle, 4);
        target.StatusEffects.Should().NotContain(e => EngravedStones.IsStatus(e.Key));
        target.EffectiveAttackPower.Should().Be(20);
    }

    [Fact]
    public void MushroomDazzleRefreshesAndLastsExactlyThreeRecipientActivations()
    {
        var actor=Hero("character.player.self",40);
        var enemy=Combatant.CreateEnemy("enemy.dazzle","Cible","Guard",100,speed:5);
        var battle=Fight([actor],[enemy]);
        var mushroom=LuminescentMushroom.Create();
        mushroom.CanConsumeInCombat.Should().BeTrue();
        mushroom.IsUsableOutsideCombat.Should().BeFalse();
        mushroom.BattleTargetingType.Should().Be("SingleEnemy");
        LuminescentMushroom.Apply(battle,actor,enemy,mushroom);
        LuminescentMushroom.Apply(battle,actor,enemy,mushroom);
        enemy.StatusEffects.Should().ContainSingle(x=>x.Key==CampaignStatusCatalog.DazzledKey).Which.Magnitude.Should().Be(-15);
        enemy.EffectiveAccuracyModifier.Should().Be(-15);
        var dto=TacticalCombatRuntimeDto.FromDomain(battle).Enemies.Single().Combatant.StatusEffects.Single(x=>x.Key==CampaignStatusCatalog.DazzledKey);
        dto.TicksRemaining.Should().Be(3*CombatTime.TicksPerTurn);
        dto.Modifiers.Should().ContainSingle(m=>m.Label=="Précision"&&m.Value==-15&&m.Unit=="PercentagePoints");
        for(int n=1;n<=3;n++)
        {
            for(int i=0;i<8&&battle.ActiveCombatantId!=enemy.Id.Value;i++)battle.AdvanceToNextCombatant();
            battle.ActiveCombatantId.Should().Be(enemy.Id.Value);
            enemy.EffectiveAccuracyModifier.Should().Be(-15);
            CombatBlindness.Consume(enemy).Should().BeFalse();
            battle.AdvanceToNextCombatant();
            enemy.EffectiveAccuracyModifier.Should().Be(n<3?-15:0);
        }
    }

    [Theory]
    [InlineData(true,.8499,-15,HitOutcome.Landed)]
    [InlineData(true,.85,-15,HitOutcome.Missed)]
    [InlineData(true,.999,0,HitOutcome.Landed)]
    [InlineData(false,.8199,-15,HitOutcome.Landed)]
    [InlineData(false,.82,-15,HitOutcome.Missed)]
    public void DazzleAffectsBothBasicAndSkillAccuracyWithoutChangingNormalBasicAttacks(bool basic,double roll,int modifier,HitOutcome expected)
    {
        HitChanceCalibration.ResolveAttack(roll,basic,modifier,0,0).Should().Be(expected);
    }

    private static Combatant Hero(string key, int speed = 10) =>
        Combatant.Create(CombatantId.New(), key, key, CombatantSide.Player, "Fighter", 100, 100, 0, 0, 100, 0,
            attackPower: 20, speed: speed, maxMana: 100, sourceDefinitionKey: key);

    private static TacticalCombat Fight(Combatant[] allies, Combatant[] enemies) =>
        TacticalCombat.Create(CombatId.New(), RunId.New(), RoomId.New(), NodeId.New(),
            allies.Select((a,i) => (a, new SideBattlePosition(SideBattleRank.Middle,i))).ToArray(),
            enemies.Select((e,i) => (e, new SideBattlePosition(SideBattleRank.Middle,i))).ToArray(),
            DateTime.UnixEpoch, emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
}
