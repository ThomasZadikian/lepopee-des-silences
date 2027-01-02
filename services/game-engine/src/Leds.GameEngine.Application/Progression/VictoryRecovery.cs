namespace Leds.GameEngine.Application.Progression;

/// <summary>Restores a tenth of each permanent resource capacity after victory.
/// Defeated heroes remain defeated; integer amounts are rounded down and capped.
/// The journey victory receipt is responsible for exactly-once application.</summary>
public readonly record struct VictoryRecovery(int Health, int Mana)
{
    public static VictoryRecovery Calculate(int health, int maxHealth, int mana, int maxMana)
    {
        if (health <= 0) return default;
        return new(Amount(health,maxHealth),Amount(mana,maxMana));
    }
    private static int Amount(int current,int maximum)
        => Math.Max(0,Math.Min(maximum/10,maximum-Math.Max(0,current)));
}
