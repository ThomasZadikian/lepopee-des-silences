using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Leds.Catalog.IntegrationTests.Items;

[Collection("CatalogApi")]
public sealed class HallCatalogVocabularyEndpointTests
{
    private readonly HttpClient _client;

    public HallCatalogVocabularyEndpointTests(CatalogApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData("item-types")]
    [InlineData("item-rarities")]
    public async Task HallVocabularySuppliesColorsAndDistinctCodes(string endpoint)
    {
        var payload = await GetPayloadAsync(endpoint);
        payload.GetProperty("version").GetString().Should().NotBeNullOrWhiteSpace();
        var definitions = payload.GetProperty("definitions").EnumerateArray().ToArray();
        definitions.Should().NotBeEmpty();
        definitions.Select(definition => definition.GetProperty("code").GetString())
            .Should().OnlyHaveUniqueItems();
        definitions.Should().OnlyContain(definition =>
            !string.IsNullOrWhiteSpace(definition.GetProperty("color").GetString()) &&
            !string.IsNullOrWhiteSpace(definition.GetProperty("displayName").GetString()) &&
            !string.IsNullOrWhiteSpace(definition.GetProperty("glyph").GetString()));
        if (endpoint == "item-rarities")
        {
            definitions.Should().ContainSingle(definition =>
                string.Equals(definition.GetProperty("code").GetString(), "chromatic", StringComparison.OrdinalIgnoreCase));
            definitions.Should().OnlyContain(definition => definition.GetProperty("palaceShardCost").GetInt32() >= 0);
        }
    }

    [Fact]
    public async Task RegisterVocabularyAndCombatMatrixAgreeOnEveryIncomingRegister()
    {
        var vocabulary = await GetPayloadAsync("emotional-registers");
        var matrix = await GetPayloadAsync("emotional-affinity-matrix");
        var definitions = vocabulary.GetProperty("definitions").EnumerateArray().ToArray();
        var codes = definitions.Select(definition => definition.GetProperty("code").GetString()).ToArray();
        var rules = matrix.GetProperty("rules").EnumerateArray().ToArray();

        codes.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        rules.Should().HaveCount(codes.Length * codes.Length);
        foreach (var definition in definitions)
        {
            var code = definition.GetProperty("code").GetString();
            var incoming = definition.GetProperty("incomingAffinities").EnumerateArray()
                .Select(rule => (
                    Source: rule.GetProperty("incomingRegister").GetString(),
                    Outcome: rule.GetProperty("outcome").GetString(),
                    Multiplier: rule.GetProperty("multiplier").GetDecimal()));
            var expected = rules.Where(rule => rule.GetProperty("defendingRegister").GetString() == code)
                .Select(rule => (
                    Source: rule.GetProperty("attackingRegister").GetString(),
                    Outcome: rule.GetProperty("outcome").GetString(),
                    Multiplier: rule.GetProperty("multiplier").GetDecimal()));
            incoming.Should().BeEquivalentTo(expected);
        }
    }

    [Fact]
    public async Task TheAnalystCombatProfileHasARegisterFromTheSharedVocabulary()
    {
        var profiles = await GetPayloadAsync("character-combat-definitions");
        var vocabulary = await GetPayloadAsync("emotional-registers");
        var analyst = profiles.GetProperty("definitions").EnumerateArray().ToArray()
            .Should().ContainSingle(definition =>
                definition.GetProperty("definitionKey").GetString() == "character.thomas").Which;
        var register = analyst.GetProperty("emotionalRegister").GetString();
        register.Should().NotBeNullOrWhiteSpace();
        vocabulary.GetProperty("definitions").EnumerateArray().ToArray()
            .Should().ContainSingle(definition => definition.GetProperty("code").GetString() == register);
    }

    private async Task<JsonElement> GetPayloadAsync(string endpoint)
    {
        using var response = await _client.GetAsync($"/api/v2/catalog/{endpoint}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
