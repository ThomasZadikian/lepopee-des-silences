using Leds.GameEngine.Domain.Rooms;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs.Dtos;

public sealed record RoomDto(
    Guid Id,
    int Depth,
    string RoomType,
    string Theme,
    string State,
    int CurrentNodeDepth,
    int MaxNodeDepth,
    int TotalNodeCount,
    RoomBossProfileDto? BossPreview,
    IReadOnlyCollection<MapNodeDto> Nodes,
    IReadOnlyCollection<MapNodeDto> AvailableNodes,
    string? ActiveClimate = null,
    PalaceRoomStateDto? PalaceState = null,
    string? CatalogRoomKey = null,
    string? CatalogName = null,
    string? CatalogNarrative = null,
    IReadOnlyCollection<GroundItemDto>? GroundItems = null,
    bool HallSconcesExtinguished = false,
    bool CanOpenEntranceMerchant = false)
{
    public static RoomDto FromDomain(
        Room room,
        IReadOnlyCollection<RunModifier>? runModifiers = null,
        IReadOnlyCollection<RunItem>? groundItems = null)
    {
        var activeClimate = ResolveActiveClimate(room, runModifiers ?? []);

        return new RoomDto(
            room.Id.Value,
            room.Depth,
            room.RoomType.ToString(),
            room.Theme,
            room.State.ToString(),
            room.CurrentNodeDepth,
            room.MaxNodeDepth,
            room.TotalNodeCount,
            room.BossProfile is null ? null : RoomBossProfileDto.FromDomain(room.BossProfile),
            room.Nodes.Select(MapNodeDto.FromDomain).ToArray(),
            room.AvailableNodes.Select(MapNodeDto.FromDomain).ToArray(),
            activeClimate,
            PalaceRoomStateDto.FromDomain(room.PalaceState),
            room.CatalogBinding?.Key,
            room.CatalogBinding?.DisplayName,
            room.CatalogBinding?.NarrativeText,
            (groundItems ?? []).Where(item => item.GroundRoomId == room.Id.Value)
                .Select(GroundItemDto.FromDomain).ToArray(),
            room.HallSconcesExtinguished);
    }

    private static string? ResolveActiveClimate(
        Room room,
        IReadOnlyCollection<RunModifier> runModifiers)
        => RoomWeather.Resolve(room.Id.Value, runModifiers)?.ToString();
}

public sealed record GroundItemDto(
    Guid Id,
    string DefinitionKey,
    string DisplayName,
    string Rarity,
    int Quantity,
    RunItemOriginDto? Origin = null)
{
    public static GroundItemDto FromDomain(RunItem item) => new(
        item.Id.Value,
        item.DefinitionKey,
        item.DisplayName,
        item.Rarity.ToString(),
        item.Quantity,
        RunItemOriginDto.FromDomain(item.Origin));
}

public sealed record PalaceRoomStateDto(
    string Key,
    string Label,
    string Description,
    string Tone)
{
    public static PalaceRoomStateDto FromDomain(PalaceRoomState state)
    {
        return state switch
        {
            PalaceRoomState.Silent => new(
                "silent",
                "Silencieuse",
                "La salle retient son souffle et pousse les ennemis a se retrancher.",
                "silent"),
            PalaceRoomState.Painful => new(
                "painful",
                "Douloureuse",
                "La salle transforme la violence directe en douleur persistante.",
                "painful"),
            PalaceRoomState.Enraged => new(
                "enraged",
                "Enragee",
                "La salle nourrit une agressivite instable.",
                "danger"),
            PalaceRoomState.Violent => new(
                "violent",
                "Violente",
                "La salle favorise les affrontements brutaux.",
                "danger"),
            _ => new(
                "neutral",
                "Neutre",
                "La salle ne manifeste pas d'etat adaptatif notable.",
                "neutral")
        };
    }
}
