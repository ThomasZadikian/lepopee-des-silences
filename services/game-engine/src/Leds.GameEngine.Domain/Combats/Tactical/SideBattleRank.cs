namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Depth from the opposing formation; a rank is independent from a unit's visual slot.</summary>
public enum SideBattleRank
{
    Front,
    Middle,
    Back
}

public readonly record struct SideBattlePosition(SideBattleRank Rank, int Slot);

public static class SideBattleRanks
{

    public static bool TryParse(string? value, out SideBattleRank rank)
    {
        rank = value switch
        {
            "front" => SideBattleRank.Front,
            "middle" => SideBattleRank.Middle,
            "back" => SideBattleRank.Back,
            _ => (SideBattleRank)(-1)
        };
        return Enum.IsDefined(rank);
    }

    public static string WireName(SideBattleRank rank) => rank.ToString().ToLowerInvariant();

    public static bool CanReachPhysically(SideBattleRank source, SideBattleRank target) =>
        (int)source + (int)target <= (int)SideBattleRank.Back;
}
