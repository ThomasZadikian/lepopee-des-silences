using Leds.GameEngine.Domain.Common;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Depth from the opposing formation; a rank is independent from a unit's visual slot.</summary>
public enum SideBattleRank
{
    Front,
    Middle,
    Back
}

public static class SideBattleRanks
{
    public const int Width = 7;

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

    // X is the persisted rank, Y is the immutable unit slot. X = 0 is reserved for fleeing.
    public static GridPosition Position(CombatantSide side, SideBattleRank rank, int slot) =>
        new(side == CombatantSide.Player ? 3 - (int)rank : 4 + (int)rank, slot);

    public static SideBattleRank At(CombatantSide side, GridPosition position)
    {
        var rank = (SideBattleRank)(side == CombatantSide.Player ? 3 - position.X : position.X - 4);
        return Enum.IsDefined(rank) ? rank : throw new DomainException("Invalid side battle slot.");
    }

    public static bool CanReachPhysically(SideBattleRank source, SideBattleRank target) =>
        (int)source + (int)target <= (int)SideBattleRank.Back;
}
