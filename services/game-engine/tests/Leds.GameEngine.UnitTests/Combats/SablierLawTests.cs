using FluentAssertions;
using Leds.GameEngine.Application.Combats;
using Leds.GameEngine.Application.Combats.EncounterDrafts;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Application.Runs.ChangeRunTalents;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;
using Leds.GameEngine.UnitTests.Common;
using Leds.GameEngine.UnitTests.Common.Factories;

namespace Leds.GameEngine.UnitTests.Combats;

public sealed class SablierLawTests
{
    [Theory]
    [InlineData(true, "Thomas")]
    [InlineData(false, "Gardien")]
    public void OpeningOrderUsesFinalSpeedWithoutChangingTheStat(bool underSablier, string first)
    {
        var battle = CreateBattle(underSablier);

        battle.Allies.Single(actor => actor.DisplayName == "Mina").EffectiveSpeed.Should().Be(23);
        battle.Allies.Single(actor => actor.DisplayName == "Thomas").EffectiveSpeed.Should().Be(18);
        battle.Enemies.Single().EffectiveSpeed.Should().Be(30);
        battle.Allies.Concat(battle.Enemies).Single(actor => actor.Id.Value == battle.ActiveCombatantId).DisplayName.Should().Be(first);
        battle.InitiativeOrder.Select(id => battle.Allies.Concat(battle.Enemies).Single(actor => actor.Id.Value == id).DisplayName).Should()
            .Equal(underSablier ? ["Thomas", "Mina", "Gardien"] : ["Gardien", "Mina", "Thomas"]);
    }

    [Fact]
    public void ResumedCombatKeepsItsTurnAndInvertsTheUpdatedSpeedOrderNextRound()
    {
        var battle = CreateBattle(underSablier: true);
        battle.AdvanceToNextCombatant();
        var current = battle.ActiveCombatantId;
        var mina = battle.Allies.Single(actor => actor.DisplayName == "Mina");
        mina.ApplyStatusEffect(CombatStatusEffect.Create("qa.slow", "Ralentissement",
            StatusEffectKind.StatModifier, 0, 0, magnitude: -8, stat: CombatStat.Speed, isPermanent: true));

        var resumed = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());
        resumed.ActiveCombatantId.Should().Be(current);
        resumed.AdvanceToNextCombatant();
        resumed.AdvanceToNextCombatant();

        resumed.RoundNumber.Should().Be(2);
        resumed.InitiativeOrder.Select(id => resumed.Allies.Concat(resumed.Enemies).Single(actor => actor.Id.Value == id).DisplayName)
            .Should().Equal("Mina", "Thomas", "Gardien");
        resumed.Allies.Single(actor => actor.DisplayName == "Mina").EffectiveSpeed.Should().Be(15);
    }

    [Fact]
    public void FileIndienneOrdersBothCampsByNameAndSurvivesPersistenceWithoutChangingSpeed()
    {
        var battle = CreateBattle(underSablier: false, underFileIndienne: true);
        var resumed = TacticalCombatPersistenceMapper.ToDomain(
            TacticalCombatPersistenceMapper.ToEntity(battle, battle.RunId.Value),
            emotionalAffinityMatrix: TestEmotionalAffinityMatrix.Create());

        var fighters = resumed.Allies.Concat(resumed.Enemies).ToDictionary(actor => actor.Id.Value);
        resumed.InitiativeOrder.Select(id => fighters[id].DisplayName).Should().Equal("Mina", "Thomas", "Z-Gardien");
        resumed.InitiativeOrder.Select(id => fighters[id].EffectiveSpeed).Should().Equal(23, 18, 30);
        for (var turn = 0; turn < 3; turn++)
            resumed.AdvanceToNextCombatant();
        resumed.RoundNumber.Should().Be(2);
        resumed.InitiativeOrder.Select(id => fighters[id].DisplayName).Should().Equal("Mina", "Thomas", "Z-Gardien");
    }

    [Theory]
    [InlineData("room.hopital", RunModifierType.HealingBlocked)]
    [InlineData("room.falaise", RunModifierType.FalaiseWind)]
    public void BoundModifiersApplyOnlyToTheirCatalogRoomAndInstance(string boundRoom, RunModifierType effect)
    {
        var run = TestGameEngineFactory.CreateRun();
        var room = run.CurrentRoom;
        var draft = new CombatEncounterDraft(run.Id.Value, room.Id.Value, room.AvailableNodes.First().Id.Value,
            "Threshold", 0, 1, "Combat",
            [new("enemy.guard", "Gardien", "", "guard", 1, 1, 3, [], [], [], "Effroi")],
            [Draft(Member("character.mina", "Mina", 0))], RoomKey: boundRoom);
        var id = CombatId.New();
        var factory = new CombatFactory();
        var modifier = RunModifier.Create(effect, 1, RunModifierDuration.UntilRoomEnds,
            "PalaceLaw", "test.bound", expiresAtRoomId: room.Id.Value);
        var local = factory.BuildRoster(id, draft, runModifiers: [modifier]);
        local.HealingBlocked.Should().Be(effect == RunModifierType.HealingBlocked);
        local.FalaiseWindEnabled.Should().Be(effect == RunModifierType.FalaiseWind);
        var otherRoom = factory.BuildRoster(id, draft with { RoomKey = "room.halldentree" }, runModifiers: [modifier]);
        otherRoom.HealingBlocked.Should().BeFalse();
        otherRoom.FalaiseWindEnabled.Should().BeFalse();
        var newInstance = factory.BuildRoster(id, draft with { RoomId = Guid.NewGuid() }, runModifiers: [modifier]);
        newInstance.HealingBlocked.Should().BeFalse();
        newInstance.FalaiseWindEnabled.Should().BeFalse();
    }

    private static TacticalCombat CreateBattle(bool underSablier, bool underFileIndienne = false)
    {
        var run = TestGameEngineFactory.CreateRun();
        var mina = Member("character.mina", "Mina", 5);
        var thomas = Member("character.thomas", "Thomas", 2);
        run.AttachPlayerSnapshot(RunPlayerSnapshot.Create(run.PlayerId, "Joueur",
            [mina, thomas], DateTimeOffset.UtcNow));
        if (underSablier)
            run.PromulgateLaw(PalaceLaw.Create("law.sablier", "Sablier renversé", "1",
                [PalaceLawDomain.Combat],
                [PalaceLawEffect.Create(RunModifierType.TurnOrderReverse, 1, RunModifierDuration.UntilRoomEnds)]));

        if (underFileIndienne)
            run.PromulgateLaw(PalaceLaw.Create("law.file-indienne", "File indienne", "1",
                [PalaceLawDomain.Combat],
                [PalaceLawEffect.Create(RunModifierType.TurnOrderLock, 1, RunModifierDuration.UntilRoomEnds)]));

        var room = run.CurrentRoom;
        var node = room.AvailableNodes.First();
        var draft = new CombatEncounterDraft(run.Id.Value, room.Id.Value, node.Id.Value,
            "Threshold", 0, node.RiskLevel, "Combat",
            [new("enemy.guard", underFileIndienne ? "Z-Gardien" : "Gardien", "", "guard", 1, 1, 3, [], [], [], "Effroi", Speed: 30)],
            [Draft(mina), Draft(thomas)]);

        var id = CombatId.New();
        var roster = new CombatFactory().BuildRoster(id, draft, runModifiers: run.RunModifiers);
        return new TacticalCombatFactory().CreateFromRoster(id, roster, room, node.Id, run, DateTime.UtcNow);
    }

    private static RunCharacterSnapshot Member(string key, string name, int points)
    {
        var member = RunCharacterSnapshot.Create(Guid.NewGuid(), key, name,
            RunCharacterStatSnapshot.Create(100, 12, 7, 0, 15, 15, 0, 50, 0), [],
            emotionalRegisterCode: "Neutral");
        member.ReplaceTalentKeys(HeroTalentTrees.For(key)!.Branches[0].Talents.Take(points).Select(t => t.Key).ToArray());
        return member;
    }

    private static CombatEncounterDraftAlly Draft(RunCharacterSnapshot member) =>
        new(member.DefinitionKey, member.DisplayName, "Companion", [], "Neutral",
            MaxVitality: 100, Speed: 15, CharacterInstanceId: member.CharacterId);
}
