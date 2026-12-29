using FluentAssertions;
using Leds.Catalog.Domain.Errors;
using Leds.Catalog.Domain.Gameplay;
using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.UnitTests.Domain.Gameplay;

public sealed class CharacterCombatDefinitionCatalogTests
{
    [Fact]
    public void Protagonist_ShouldUseNeutralAsValidatedNaturalElement()
    {
        var protagonist = CharacterCombatDefinitionCatalog.GetRequired("character.player.self");

        protagonist.EmotionalRegister.Should().Be(EmotionalRegister.Neutral);
        protagonist.Kind.Should().Be(CharacterKind.Protagonist);
    }

    [Theory]
    [InlineData("character.thomas", EmotionalRegister.Neutral)]
    [InlineData("character.mane", EmotionalRegister.Neutral)]
    [InlineData("character.mina", EmotionalRegister.Neutral)]
    [InlineData("character.elise", EmotionalRegister.Neutral)]
    [InlineData("character.john", EmotionalRegister.Neutral)]
    public void GetRequired_ShouldExposeValidatedNaturalRegister(
        string definitionKey,
        EmotionalRegister expected)
    {
        var definition = CharacterCombatDefinitionCatalog.GetRequired(definitionKey);

        definition.EmotionalRegister.Should().Be(expected);
        definition.Kind.Should().Be(CharacterKind.Companion);
    }

    [Fact]
    public void GetRequired_ShouldRejectUnknownCharacter()
    {
        var act = () => CharacterCombatDefinitionCatalog.GetRequired("character.unknown");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Definitions_ShouldHaveUniqueKeys()
    {
        CharacterCombatDefinitionCatalog.All.Select(d => d.DefinitionKey)
            .Should().OnlyHaveUniqueItems();
    }
}
