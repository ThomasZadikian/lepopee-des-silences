using System.Text.Json;
using Leds.Player.Api.Controllers;

namespace Leds.Player.IntegrationTests.Controllers;

public sealed class InternalRequestContractTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly Guid Id = Guid.Parse("cd367f29-99b9-4959-a8f7-a8c0b4415b42");

    [Fact]
    public void AmountsAndIdentifiersRequirePresence()
    {
        AssertRequired(new AwardCurrencyRequest(10), "amount");
        AssertRequired(new SpendCurrencyRequest(10), "amount");
        AssertRequired(new AwardHimLitCurrencyRequest(10), "amount");
        AssertRequired(new SpendHimLitCurrencyRequest(10), "amount");
        AssertRequired(new AddPermanentItemsRequest(Id, ["item-1"], null), "characterId");
        AssertRequired(new UpsertNpcReputationScoresRequest(Id, []), "sourceRunId");
        AssertRequired(new RunOutcomeRequest(Id, "RunFailedIntegrationEvent", "v1",
            DateTime.UnixEpoch, "{}"), "eventId", "occurredAtUtc");
    }

    [Fact]
    public void RecruitCompanionRequiresTheAuthoredStatsButAcceptsZeroAndOptionalMagic()
    {
        var written = new RecruitCompanionRequest("Compagnon", 10, 4, 0, 0, 2, 0, 0, 0, 0, ["skill.basic.guard"]);
        AssertRequired(written, "maxVitality", "attackPower", "defense", "startingGuard", "speed",
            "initiative", "focus", "mana", "charge");

        var json = JsonSerializer.SerializeToNode(written, JsonOptions)!.AsObject();
        json.Remove("magicAttack");
        json.Remove("magicDefense");
        var read = json.Deserialize<RecruitCompanionRequest>(JsonOptions);
        Assert.Equal(0, read!.MagicAttack);
        Assert.Equal(0, read.MagicDefense);
        Assert.Equal(0, read.Defense);
        Assert.Equal(0, read.Mana);
    }

    [Fact]
    public void MainStoryDistinguishesFalseFromAnAbsentFlag()
    {
        AssertRequired(new AdvanceMainStoryRequest("story", "v1", "chapter", null, [], [], false), "complete");
        var json = """{"sequenceKey":"story","sequenceVersion":"v1","stepKey":"chapter","unlockedRoomKeys":[],"visibleRoomKeys":[],"complete":false}""";
        Assert.False(JsonSerializer.Deserialize<AdvanceMainStoryRequest>(json, JsonOptions)!.Complete);
    }

    private static void AssertRequired<T>(T request, params string[] fields)
    {
        var json = JsonSerializer.SerializeToNode(request, JsonOptions)!.AsObject();
        Assert.NotNull(json.Deserialize<T>(JsonOptions));
        foreach (var field in fields)
        {
            var withoutField = json.DeepClone().AsObject();
            Assert.True(withoutField.Remove(field));
            Assert.Throws<JsonException>(() => withoutField.Deserialize<T>(JsonOptions));
        }
    }
}
