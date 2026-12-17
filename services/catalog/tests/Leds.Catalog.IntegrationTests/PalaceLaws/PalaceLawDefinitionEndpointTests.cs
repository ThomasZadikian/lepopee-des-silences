using FluentAssertions;
using System.Net;
using System.Net.Http.Json;

namespace Leds.Catalog.IntegrationTests.PalaceLaws;

[Collection("CatalogApi")]
public sealed class PalaceLawDefinitionEndpointTests
{
    private readonly HttpClient _client;

    public PalaceLawDefinitionEndpointTests(CatalogApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ListPalaceLaws_ShouldReturnActiveDefinitions()
    {
        var response = await _client.GetAsync("/api/v2/catalog/palace-laws");

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            because: body);

        var payload = await response.Content
            .ReadFromJsonAsync<ListPalaceLawDefinitionsResponse>();

        payload.Should().NotBeNull();
        payload!.Definitions.Should().NotBeEmpty();
        payload.Definitions.Should().OnlyContain(definition =>
            definition.Status == "Active");

        payload.Definitions.Select(definition => definition.Key)
            .Should()
            .Contain("fixture.law.silence");
    }

    [Fact]
    public async Task GetPalaceLawByKey_ShouldReturnDefinition_WhenKeyExists()
    {
        var response = await _client.GetAsync(
            "/api/v2/catalog/palace-laws/fixture.law.silence");

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(
            HttpStatusCode.OK,
            because: body);

        var payload = await response.Content
            .ReadFromJsonAsync<GetPalaceLawDefinitionResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();

        payload.Definition!.Key.Should().Be("fixture.law.silence");
        payload.Definition.Name.Should().Be("Test law");
        payload.Definition.Status.Should().Be("Active");
        payload.Definition.Visibility.Should().Be("Visible");
        payload.Definition.ImpactDomains.Should().Contain("Combat");
    }

    [Fact]
    public async Task GetPalaceLawByKey_ShouldReturnNotFound_WhenKeyDoesNotExist()
    {
        var response = await _client.GetAsync(
            "/api/v2/catalog/palace-laws/unknown-law");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetPalaceLawByKey_ShouldReturnBadRequest_WhenKeyIsWhitespace()
    {
        var response = await _client.GetAsync(
            "/api/v2/catalog/palace-laws/%20%20%20");

        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(
            HttpStatusCode.BadRequest,
            because: body);

        body.Should().Contain("Palace law definition key is required.");
    }

    [Theory]
    [InlineData("law.duel", "EnableDuelDamageAsymmetry", 1)]
    [InlineData("law.curee", "EnableLowHpDamageAmplification", 1)]
    [InlineData("law.ecriture", "EnableDotDurationExtension", 2)]
    [InlineData("law.sablier", "EnableTurnOrderReverse", 1)]
    public async Task CampaignStartupPublishesGlobalRoomScopedLaws(string key, string effectType, int value)
    {
        using var response = await _client.GetAsync($"/api/v2/catalog/palace-laws/{key}");
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var payload = await response.Content.ReadFromJsonAsync<GetPalaceLawDefinitionResponse>();
        var definition = payload!.Definition!;
        definition.Status.Should().Be("Active");
        definition.RoomKey.Should().BeNull();
        definition.Effects.Should().ContainSingle(effect =>
            effect.EffectType == effectType && effect.Value == value && effect.Duration == "UntilRoomEnds");
    }

    [Fact]
    public async Task CampaignPublishesTheCompleteRetainedSetWithOnlyTwoRoomBoundDefinitions()
    {
        var response = await _client.GetFromJsonAsync<ListPalaceLawDefinitionsResponse>("/api/v2/catalog/palace-laws");
        var campaign = response!.Definitions.Where(law => law.Key.StartsWith("law.", StringComparison.Ordinal)).ToArray();
        campaign.Select(law => law.Key).Should().BeEquivalentTo(new[]
        {
            "law.duel", "law.curee", "law.ecriture", "law.sablier", "law.file-indienne", "law.devoration",
            "law.treizieme-coup", "law.premiere-impression", "law.destinee", "law.pieds-essuyes", "law.silence-du",
            "law.tapis-propre", "law.troisieme-tasse", "law.poches-cousues", "law.pas-leger", "law.hote-genereux",
            "law.souvenir-doux", "law.portes-ouvertes", "law.eloge-funebre", "law.miroir", "law.voile",
            "law.accords", "law.deuil-sec", "law.maree-haute", "law.repit", "law.visites-terminees", "law.falaise",
        });
        campaign.Should().OnlyContain(law => law.Status == "Active" && law.Effects.Count > 0);
        campaign.SelectMany(law => law.Effects).Should().OnlyContain(effect => effect.Duration == "UntilRoomEnds");
        campaign.Where(law => law.RoomKey is not null).Select(law => (law.Key, law.RoomKey))
            .Should().BeEquivalentTo(new (string, string?)[]
            {
                ("law.visites-terminees", "room.hopital"), ("law.falaise", "room.falaise"),
            });
        campaign.Single(law => law.Key == "law.repit").Effects.Select(effect => effect.EffectType)
            .Should().BeEquivalentTo("ApplyRoomClimate", "EnableSuspendSevereLaws");
    }

    private sealed record ListPalaceLawDefinitionsResponse(
        IReadOnlyCollection<PalaceLawDefinitionDto> Definitions);

    private sealed record GetPalaceLawDefinitionResponse(
        PalaceLawDefinitionDto? Definition);

    private sealed record PalaceLawDefinitionDto(
        Guid Id,
        string Key,
        string Name,
        string Description,
        string Version,
        string Status,
        string Visibility,
        int Priority,
        IReadOnlyCollection<string> ImpactDomains,
        string? RoomKey,
        IReadOnlyCollection<LawEffectDto> Effects);

    private sealed record LawEffectDto(string EffectType, decimal Value, string Duration);
}
