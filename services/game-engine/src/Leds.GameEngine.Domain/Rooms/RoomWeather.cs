using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Selection;

namespace Leds.GameEngine.Domain.Rooms;

/// <summary>Stable codes shared by persisted run modifiers, encounters and the client.</summary>
public enum RoomClimate
{
    Grey = 1,
    Rain = 2,
    Heatwave = 3,
    Hail = 4,
    Brume = 5,
    Orage = 6,
    PluieDeCendres = 7,
    PluieViolacee = 8,
    Accalmie = 9,
}

public static class RoomWeather
{
    public const string AmbientSource = "AmbientWeather";
    public const string ItemSource = "Item";
    public const string DevToolsSource = "DevTools";

    // Accalmie is common. The more disruptive event climates are less frequent.
    private static readonly (RoomClimate Climate, int Weight)[] CampaignPool =
    [
        (RoomClimate.Accalmie, 30),
        (RoomClimate.Grey, 12),
        (RoomClimate.Rain, 12),
        (RoomClimate.Brume, 12),
        (RoomClimate.Heatwave, 8),
        (RoomClimate.Orage, 8),
        (RoomClimate.Hail, 6),
        (RoomClimate.PluieDeCendres, 6),
        (RoomClimate.PluieViolacee, 6),
    ];

    public static RoomClimate Draw(string runSeed, Guid runId, Guid roomId)
    {
        var draw = DeterministicSampler.NextUnitInterval($"{runSeed}:ambient-weather", runId, roomId, 0)
            * CampaignPool.Sum(entry => entry.Weight);
        foreach (var (climate, weight) in CampaignPool)
        {
            if (draw < weight)
                return climate;
            draw -= weight;
        }

        return CampaignPool[^1].Climate;
    }

    /// <summary>One winner per room: explicit override, weather item, climate law, then ambient.</summary>
    public static RunModifier? ModifierFor(Guid roomId, IEnumerable<RunModifier> modifiers) =>
        modifiers
            .Where(modifier => IsInRoom(modifier, roomId) && !modifier.IsConsumed)
            .OrderByDescending(modifier => Priority(modifier.SourceType))
            .ThenByDescending(modifier => modifier.CreatedAtUtc)
            .ThenByDescending(modifier => modifier.Id.Value)
            .FirstOrDefault();

    public static RoomClimate? Resolve(Guid roomId, IEnumerable<RunModifier> modifiers) =>
        ModifierFor(roomId, modifiers)?.Value switch
        {
            1 => RoomClimate.Grey,
            2 => RoomClimate.Rain,
            3 => RoomClimate.Heatwave,
            4 => RoomClimate.Hail,
            5 => RoomClimate.Brume,
            6 => RoomClimate.Orage,
            7 => RoomClimate.PluieDeCendres,
            8 => RoomClimate.PluieViolacee,
            9 => RoomClimate.Accalmie,
            _ => null
        };

    public static bool IsInRoom(RunModifier modifier, Guid roomId) =>
        modifier.Type == RunModifierType.RoomClimate && modifier.ExpiresAtRoomId == roomId;

    private static int Priority(string sourceType) => sourceType switch
    {
        DevToolsSource => 3,
        ItemSource => 2,
        "PalaceLaw" => 1,
        _ => 0
    };
}
