using FluentAssertions;
using System.Net;
using System.Net.Http.Json;

namespace Leds.Catalog.IntegrationTests.Rooms;

[Collection("CatalogApi")]
public sealed class RoomDefinitionEndpointTests
{
    private readonly HttpClient _client;

    public RoomDefinitionEndpointTests(CatalogApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ListRoomDefinitions_ShouldReturnActiveDefinitions()
    {
        var response = await _client.GetAsync("/api/v2/catalog/room-definitions");
        var body = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, because: body);

        var payload = await response.Content.ReadFromJsonAsync<ListRoomDefinitionsResponse>();

        payload.Should().NotBeNull();
        payload!.Definitions.Should().NotBeEmpty();
        payload.Definitions.Should().OnlyContain(definition => definition.Status == "Active");
    }

    [Fact]
    public async Task ListRoomDefinitions_ShouldExposePalaisEntryRoomWithReachableChildren()
    {
        var response = await _client.GetAsync("/api/v2/catalog/room-definitions");
        var payload = await response.Content.ReadFromJsonAsync<ListRoomDefinitionsResponse>();

        var entry = payload!.Definitions.Should().ContainSingle(d => d.Key == "fixture.room.main-entry").Subject;

        entry.WorldKey.Should().Be("fixture-world");
        entry.IsWorldEntryRoom.Should().BeTrue();
    }

    [Fact]
    public async Task ListRoomDefinitions_ShouldExposeSecondWorldEntryRoom()
    {
        var response = await _client.GetAsync("/api/v2/catalog/room-definitions");
        var payload = await response.Content.ReadFromJsonAsync<ListRoomDefinitionsResponse>();

        var hub = payload!.Definitions.Should()
            .ContainSingle(d => d.Key == "fixture.room.sandbox").Subject;

        hub.WorldKey.Should().Be("fixture-sandbox");
        hub.IsWorldEntryRoom.Should().BeTrue();
        hub.MinDepth.Should().Be(0);
        hub.MaxDepth.Should().Be(0);
    }

    [Fact]
    public async Task ListRoomDefinitions_ShouldResolveStrictChain()
    {
        var response = await _client.GetAsync("/api/v2/catalog/room-definitions");
        var payload = await response.Content.ReadFromJsonAsync<ListRoomDefinitionsResponse>();

        var chainHead = payload!.Definitions.Should().ContainSingle(d => d.Key == "fixture.room.chain-head").Subject;

        chainHead.TriggersStrictChain.Should().BeTrue();
        chainHead.ReachableRoomKeys.Should().BeEquivalentTo("fixture.room.chain-middle");

        var chainEnd = payload.Definitions.Should().ContainSingle(d => d.Key == "fixture.room.chain-end").Subject;
        chainEnd.ReachableRoomKeys.Should().BeEmpty();
    }

    private sealed record ListRoomDefinitionsResponse(IReadOnlyCollection<RoomDefinitionResponseDto> Definitions);

    private sealed record RoomDefinitionResponseDto(
        Guid Id, string Key, string DisplayName, string Description, string? NarrativeText,
        string RoomFamily, string RoomRarity, string Theme,
        int? MinDepth, int? MaxDepth, int BaseWeight, string? SelectionGroup,
        string? EnemyPoolKey, string? RewardPoolKey, string? LawPoolKey, string? CursePoolKey,
        string? SpecialMechanicKey, string? BossDefinitionKey,
        bool IsUnique, bool IsCulturalEcho,
        string? WorldKey, bool IsWorldEntryRoom, bool TriggersStrictChain,
        IReadOnlyCollection<string> ReachableRoomKeys,
        string Version, string Status);
}
