using Leds.GameEngine.Application.Runs;

namespace Leds.GameEngine.UnitTests.Runs;

public sealed class CampaignHeroNamesTests
{
    [Theory]
    [InlineData("character.mane", "Mané", "Hizumi Mastore")]
    [InlineData("character.thomas", "Thomas", "Satyr Omoncul")]
    [InlineData("character.mina", "Mina", "Mina Omoncul")]
    [InlineData("character.thomas", "Satyr Rastre", "Satyr Omoncul")]
    [InlineData("character.mina", "Mina Rastre", "Mina Omoncul")]
    [InlineData("character.player.self", "Emma", "Emma Hisore")]
    [InlineData("character.player.self", "Jean Luc hisore ", "Jean Luc Hisore")]
    [InlineData("player.self", "Emma Hisore", "Emma Hisore")]
    [InlineData("enemy.other", "Mina", "Mina")]
    public void Resolves_story_names_without_replacing_the_players_first_name_or_other_characters(
        string key, string name, string expected)
    {
        Assert.Equal(expected, CampaignHeroNames.Display(key, name));
        Assert.Equal(expected, CampaignHeroNames.Display(key, expected));
    }
}
