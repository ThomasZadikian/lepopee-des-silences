using Leds.GameEngine.Application.Catalog;
using Leds.GameEngine.Domain.PalaceLaws;
using Leds.GameEngine.Domain.Rooms;

namespace Leds.GameEngine.Application.Combats.EncounterDrafts;

public sealed record CombatEncounterDraftContext(
    Guid RunId,
    Guid RoomId,
    Guid NodeId,
    string RoomType,
    int RoomIndex,
    int RiskLevel,
    string EncounterType,
    int EnemyCount,
    int NodeDepth = 0,
    IReadOnlyCollection<ActivePalaceLaw>? ActivePalaceLaws = null,
    string? RoomClimate = null,
    IReadOnlyCollection<CombatEncounterDraftAlly>? PartyAllies = null,
    string? RoomKey = null,
    string? InfiniteWayEncounterSeed = null,
    int HeroLevel = 1,
    int CompletedRooms = 0,
    bool IsHallButlerEncounter = false,
    CatalogEnemyDefinition? AuthoredHallWatcher = null);