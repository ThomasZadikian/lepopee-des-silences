using System.Text.Json;
using FluentAssertions;
using Leds.GameEngine.Application.Rewards.Dtos;
using Leds.GameEngine.Infrastructure.Persistence.Entities;
using Leds.GameEngine.Infrastructure.Persistence.Mappers;

namespace Leds.GameEngine.UnitTests.Infrastructure.Persistence;

public sealed class LegacyRewardPricePersistenceTests
{
    [Fact]
    public void RehydratedOffer_ExposesOnlyItsPalacePrice_WithoutChangingHistory()
    {
        var persisted = new RewardOptionEntity
        {
            Id = Guid.NewGuid(),
            RewardType = "TemporaryItem",
            Label = "Objet épique",
            Description = "Un objet à vendre.",
            PayloadKey = "item:epic:Objet épique:Un objet à vendre.:Consumable:Epic:Heal:10",
            PalaceShardCost = 500,
            HimLitShardCost = 25
        };

        var domain = RunPersistenceMapper.ToRewardChoiceDomain(persisted);
        var contract = JsonSerializer.SerializeToElement(
            RewardChoiceDto.FromDomain(domain),
            JsonSerializerOptions.Web);

        contract.GetProperty("palaceShardCost").GetInt32().Should().Be(500);
        contract.TryGetProperty("himLitShardCost", out _).Should().BeFalse();
        persisted.HimLitShardCost.Should().Be(25);
    }
}
