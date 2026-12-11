using FluentAssertions;
using Leds.GameEngine.Domain.Rewards;

namespace Leds.GameEngine.UnitTests.Rewards;

public sealed class ItemPricingTests
{
    [Theory]
    [InlineData("Common", 150)]
    [InlineData("Uncommon", 250)]
    [InlineData("Rare", 350)]
    [InlineData("Epic", 500)]
    [InlineData("Legendary", 750)]
    [InlineData("Unique", 1000)]
    public void ForRarity_ShouldReturnFixedCost_ForEachTier(
        string rarity, int expectedPalaceShardCost)
    {
        var palaceShardCost = ItemPricing.ForRarity(rarity);

        palaceShardCost.Should().Be(expectedPalaceShardCost);
    }

    [Theory]
    [InlineData("common")]
    [InlineData("UNIQUE")]
    [InlineData("  Epic  ")]
    public void ForRarity_ShouldBeCaseAndWhitespaceInsensitive(string rarity)
    {
        var act = () => ItemPricing.ForRarity(rarity);

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("NotARarity")]
    public void ForRarity_ShouldDefaultToCommonPricing_ForUnknownOrMissingRarity(string? rarity)
    {
        var palaceShardCost = ItemPricing.ForRarity(rarity);

        palaceShardCost.Should().Be(150);
    }
}
