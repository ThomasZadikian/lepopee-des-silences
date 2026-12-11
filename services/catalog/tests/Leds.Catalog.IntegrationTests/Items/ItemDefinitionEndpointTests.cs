using System.Net;
using System.Net.Http.Json;
using FluentAssertions;

namespace Leds.Catalog.IntegrationTests.Items;

[Collection("CatalogApi")]
public sealed class ItemDefinitionEndpointTests
{
    private readonly HttpClient _client;

    public ItemDefinitionEndpointTests(CatalogApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldReportPermanentEligible_ForPermanentDurationItem()
    {
        // fixture.item.ledger is seeded with Duration="Permanent" (a unique lore relic) —
        // this asserts that flag now genuinely drives IsPermanentEligible end-to-end.
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.ledger");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.IsPermanentEligible.Should().BeTrue();
        payload.Definition.EquipmentEffects.Should().NotBeNull();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldReportNotPermanentEligible_ForRunOnlyDurationItem()
    {
        // fixture.item.lantern is seeded with Duration="RunOnly".
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.lantern");
        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.IsPermanentEligible.Should().BeFalse();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldReportContainer_ForFioleDeCristal()
    {
        // fixture.item.flask is seeded with IsContainer=true, ContainerCapacity=1.
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.flask");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.IsContainer.Should().BeTrue();
        payload.Definition.ContainerCapacity.Should().Be(1);
        payload.Definition.IsLiquid.Should().BeFalse();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldReportNotContainer_ForRegularItem()
    {
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.lantern");
        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.IsContainer.Should().BeFalse();
        payload.Definition.ContainerCapacity.Should().BeNull();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldExposeDamageReductionEquipmentEffect_ForCraieCreatrice()
    {
        // fixture.item.chalk is seeded with a DamageReductionByType equipment effect.
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.chalk");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.EquipmentEffects.Should().ContainSingle();
    }

    [Fact]
    public async Task ListActive_ShouldReturnSeededItems_IncludingTome38()
    {
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<ListActiveItemDefinitionsResponse>();

        payload.Should().NotBeNull();
        payload!.Definitions.Should().NotBeEmpty();
        payload.Definitions.Should().Contain(d => d.Key == "fixture.item.ledger");
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldExposeFixedRarityCost_ForUniqueItem()
    {
        // fixture.item.ledger is seeded with Rarity="Unique" → 1000 Éclats du Palais.
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.ledger");
        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.PalaceShardCost.Should().Be(1000);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        body.GetProperty("definition").TryGetProperty("himLitShardCost", out _).Should().BeFalse();
    }

    [Fact]
    public async Task GetItemDefinitionByKey_ShouldExposeFixedRarityCost_ForRareItem()
    {
        // fixture.item.journal is seeded with Rarity="Rare" → 350 Éclats du Palais.
        var response = await _client.GetAsync("/api/v2/catalog/item-definitions/fixture.item.journal");
        var payload = await response.Content.ReadFromJsonAsync<GetItemDefinitionByKeyResponse>();

        payload.Should().NotBeNull();
        payload!.Definition.Should().NotBeNull();
        payload.Definition!.PalaceShardCost.Should().Be(350);
    }

    private sealed record ListActiveItemDefinitionsResponse(IReadOnlyCollection<ItemDefinitionResponseDto> Definitions);

    private sealed record GetItemDefinitionByKeyResponse(ItemDefinitionResponseDto? Definition);

    private sealed record ItemDefinitionResponseDto(
        Guid Id, string Key, string Version, string DisplayName, string Description, string? NarrativeText,
        string Category, string FlavorTag, string Rarity, string UsageMode, string Lifecycle, string StackPolicy,
        int MaxStack, bool IsUsableInCombat, bool IsUsableOutsideCombat, string Status,
        bool IsPermanentEligible, IReadOnlyCollection<object> EquipmentEffects,
        bool IsContainer, int? ContainerCapacity, bool IsLiquid,
        int PalaceShardCost);
}
