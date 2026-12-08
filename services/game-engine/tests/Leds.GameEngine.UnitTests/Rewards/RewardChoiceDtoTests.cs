using FluentAssertions;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Domain.Rewards;

namespace Leds.GameEngine.UnitTests.Rewards;

public sealed class RewardChoiceDtoTests
{
    [Theory]
    [InlineData("item:weapon.lame:Lame:Une arme:Weapon:Legendary:None:0", "Legendary")]
    [InlineData("item:coat:Manteau:Défense : très haute:Equipment:rare:None:0", "Rare")]
    [InlineData("item:tea:Thé:Soin:Consumable:999:Heal:10", null)]
    [InlineData("heal:10", null)]
    public void FromDomain_ShouldExposeCanonicalRarityOnlyForItemPayloads(string payloadKey, string? expected)
    {
        var choice = RewardChoice.Create(RewardType.TemporaryItem, "Objet", "Description", payloadKey);
        RewardChoiceDto.FromDomain(choice).Rarity.Should().Be(expected);
    }

    [Fact]
    public void FromDomain_ShouldNotAssignRarityToAHeal()
    {
        var choice = RewardChoice.Create(RewardType.Heal, "Soin", "Rend des PV", "heal:10");
        RewardChoiceDto.FromDomain(choice).Rarity.Should().BeNull();
    }
}
