using Leds.Player.Domain.Common;

namespace Leds.Player.Domain.Players;

public sealed class PlayerProgression
{
    private PlayerProgression(
        int totalRunsStarted,
        int totalRunsCompleted,
        int totalRunsFailed,
        int totalRunsAbandoned,
        int unspentStatPoints,
        int totalStatPointsEarned,
        int palaceShardCount)
    {
        TotalRunsStarted = totalRunsStarted;
        TotalRunsCompleted = totalRunsCompleted;
        TotalRunsFailed = totalRunsFailed;
        TotalRunsAbandoned = totalRunsAbandoned;
        UnspentStatPoints = unspentStatPoints;
        TotalStatPointsEarned = totalStatPointsEarned;
        PalaceShardCount = palaceShardCount;
    }

    public int TotalRunsStarted { get; private set; }
    public int TotalRunsCompleted { get; private set; }
    public int TotalRunsFailed { get; private set; }
    public int TotalRunsAbandoned { get; private set; }
    /// <summary>Historical save compatibility only; permanent stat-point progression is retired.</summary>
    public int UnspentStatPoints { get; private set; }
    /// <summary>Historical save compatibility only; permanent stat-point progression is retired.</summary>
    public int TotalStatPointsEarned { get; private set; }

    /// <summary>
    /// "Éclats du Palais" — the player's persistent currency (John's rare offering).
    /// </summary>
    public int PalaceShardCount { get; private set; }

    public static PlayerProgression CreateDefault()
    {
        return new PlayerProgression(0, 0, 0, 0, 0, 0, 0);
    }

    public void IncrementRunsStarted() => TotalRunsStarted++;
    public void IncrementRunsCompleted() => TotalRunsCompleted++;
    public void IncrementRunsFailed() => TotalRunsFailed++;
    public void IncrementRunsAbandoned() => TotalRunsAbandoned++;

    /// <summary>
    /// Rehydrates player progression from a trusted persistence snapshot.
    /// This method must not be used to create new progression.
    /// </summary>
    public static PlayerProgression Rehydrate(
        int totalRunsStarted,
        int totalRunsCompleted,
        int totalRunsFailed,
        int totalRunsAbandoned = 0,
        int unspentStatPoints = 0,
        int totalStatPointsEarned = 0,
        int palaceShardCount = 0)
    {
        return new PlayerProgression(totalRunsStarted, totalRunsCompleted, totalRunsFailed, totalRunsAbandoned, unspentStatPoints, totalStatPointsEarned, palaceShardCount);
    }

    /// <summary>
    /// Awards "Éclats du Palais", the player's persistent currency (John's rare offering).
    /// </summary>
    public void AwardCurrency(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Currency amount must be positive.");

        PalaceShardCount += amount;
    }

    /// <summary>
    /// Spends "Éclats du Palais" if the player can afford it. Returns false (rather
    /// than throwing) on insufficient funds — insolvency is an expected outcome for
    /// callers like "Loi de l'Impôt du Seuil", not an exceptional one.
    /// </summary>
    public bool TrySpendCurrency(int amount)
    {
        if (amount <= 0)
            throw new DomainException("Currency amount must be positive.");

        if (PalaceShardCount < amount)
            return false;

        PalaceShardCount -= amount;
        return true;
    }

}
