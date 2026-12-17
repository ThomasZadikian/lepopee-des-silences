using FluentAssertions;
using Leds.Catalog.Domain.Items;

namespace Leds.Catalog.UnitTests.Domain.Items;

public sealed class ItemPricingTests
{
    [Theory]
    [InlineData(ItemRarity.Common, 150)]
    [InlineData(ItemRarity.Uncommon, 250)]
    [InlineData(ItemRarity.Rare, 350)]
    [InlineData(ItemRarity.Epic, 500)]
    [InlineData(ItemRarity.Legendary, 750)]
    [InlineData(ItemRarity.Unique, 1000)]
    public void ForRarity_ShouldReturnFixedCost_ForEachTier(
        ItemRarity rarity, int expectedPalaceShardCost)
    {
        var palaceShardCost = ItemPricing.ForRarity(rarity);

        palaceShardCost.Should().Be(expectedPalaceShardCost);
    }

    [Theory]
    [InlineData("common", 150)]
    [InlineData("UNIQUE", 1000)]
    [InlineData("Legendary", 750)]
    public void ForRarity_ShouldParseStringCaseInsensitively(
        string rarity, int expectedPalaceShardCost)
    {
        var palaceShardCost = ItemPricing.ForRarity(rarity);

        palaceShardCost.Should().Be(expectedPalaceShardCost);
    }

    [Fact]
    public void ForRarity_ShouldThrow_ForUnknownEnumValue()
    {
        var action = () => ItemPricing.ForRarity((ItemRarity)999);

        action.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ForRarity_ShouldThrow_ForUnknownStringValue()
    {
        var action = () => ItemPricing.ForRarity("NotARarity");

        action.Should().Throw<ArgumentException>();
    }
}
