namespace Leds.GameEngine.Domain.Combats;

/// <summary>A free innate ability, one authored branch, then its optional final talent.</summary>
public readonly record struct CombatTalentProgression
{
    public const int StatPercentPerPoint = 10;

    public CombatTalentProgression(int branchSize, int branchRank, bool finalUnlocked = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(branchSize);
        ArgumentOutOfRangeException.ThrowIfNegative(branchRank);
        if (branchRank > branchSize || (finalUnlocked && (branchSize == 0 || branchRank != branchSize)))
            throw new ArgumentOutOfRangeException(nameof(branchRank), "Unlock the whole branch before its final talent.");
        BranchSize = branchSize;
        BranchRank = branchRank;
        FinalUnlocked = finalUnlocked;
    }

    public int BranchSize { get; }
    public int BranchRank { get; }
    public bool FinalUnlocked { get; }
    public int Points => BranchRank + (FinalUnlocked ? 1 : 0);
    public int Level => 1 + Points;
    public int StatBonusPercent => StatPercentPerPoint * Points;

    internal static int Scale(int value, int percent)
        => value == int.MaxValue ? value : (int)Math.Round(value * (1m + percent / 100m), MidpointRounding.AwayFromZero);
}
