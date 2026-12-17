namespace Leds.GameEngine.Domain.Combats;

/// <summary>The contribution of completed rooms to an enemy's additive base-stat bonuses.</summary>
public static class EnemyRoomProgression
{
    public static int StatBonusPercent(int completedRooms) => checked(2 * Math.Max(0, completedRooms));
}
