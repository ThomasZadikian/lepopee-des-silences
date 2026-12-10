using FluentAssertions;
using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Application.Players.Ports;
using Leds.GameEngine.Application.Runs.StartRun;

namespace Leds.GameEngine.UnitTests.Runs.StartRun;

public sealed class HallStartingPartyTests
{
    [Fact]
    public void Fill_UsesAuthoredKitsForTheThreeFreeSeatsWithoutTouchingThePermanentRoster()
    {
        var protagonist = Player("character.player.self");
        var selected = new[] { protagonist };
        var firstRun = HallStartingParty.Fill(selected,
            [Npc("john"), Npc("thomas"), Npc("mina"), Npc("mane")],
            ["character.mina", "character.thomas", "character.mane", "character.john"]).ToArray();
        var secondRun = HallStartingParty.Fill(selected, [Npc("mina")], ["character.mina"]).ToArray();

        selected.Should().ContainSingle();
        firstRun.Select(character => character.DefinitionKey)
            .Should().Equal(protagonist.DefinitionKey, "character.mina", "character.thomas", "character.mane");
        firstRun[0].CharacterId.Should().Be(protagonist.CharacterId);
        firstRun[1].Stats.MaxVitality.Should().Be(65);
        firstRun[1].SkillKeys.Should().Equal("skill.basic.strike", "skill.test");
        firstRun[1].EquippedItems.Should().BeEmpty();
        firstRun[1].CharacterId.Should().NotBe(secondRun[1].CharacterId);
    }

    [Fact]
    public void Fill_KeepsPermanentCompanionBeforeLoanedCompanionsWithoutADuplicate()
    {
        var owned = Player("character.mina");
        var group = HallStartingParty.Fill([Player("character.player.self"), owned],
            [Npc("mina"), Npc("thomas"), Npc("mane"), Npc("john")],
            ["character.mina", "character.thomas", "character.mane", "character.john"]).ToArray();

        group.Should().HaveCount(4);
        group[1].CharacterId.Should().Be(owned.CharacterId);
        group.Select(x => x.DefinitionKey).Should().OnlyHaveUniqueItems();
        group.Should().NotContain(x => x.DefinitionKey == "character.john");
    }

    [Fact]
    public void Fill_DoesNotFabricateMissingCombatDefinitionsOrAProtagonist()
    {
        HallStartingParty.Fill([], [Npc("mina")], ["character.mina"]).Should().BeEmpty();
        var player = Player("character.player.self");
        HallStartingParty.Fill([player], [Npc("mina")], []).Should().Equal(player);
    }

    [Fact]
    public void Fill_UsesTheCanonicalHallPartyEvenWhenAnExistingCompanionWouldOccupyTheLastSeat()
    {
        var player = Player("character.player.self");
        var elise = Player("character.elise");
        var mina = Player("character.mina");
        var john = Player("character.john");
        var collection = new[] { player, elise, mina, john };
        var canonical = new[] { "mina", "thomas", "mane" }.Select(slug =>
            Npc(slug) with { Key = $"npc.hall-starter-{slug}" }).ToArray();

        var members = HallStartingParty.Fill(collection, canonical,
            ["character.mina", "character.thomas", "character.mane", "character.elise", "character.john"]).ToArray();

        members.Select(member => member.DefinitionKey)
            .Should().Equal("character.player.self", "character.mina", "character.thomas", "character.mane");
        members[1].CharacterId.Should().Be(mina.CharacterId);
        collection.Should().Contain(elise);
    }

    private static PlayerRunSnapshotCharacter Player(string key) => new(Guid.NewGuid(), key, key,
        new PlayerRunSnapshotCharacterStats(100, 10, 5, 0, 10, 10, 0, 20, 0), []);

    private static CatalogNpcDefinition Npc(string id) =>
        new($"npc.{id}", id, "", [], [], [], [],
            Offerings: [new($"offer.{id}.companion", "Companion", $"character.{id}", 1, true, [],
                new CatalogCompanionKit(65, 5, 5, 2, 10, 9, 5, 55, 0, ["skill.basic.strike", "skill.test"]))]);
}
