namespace Leds.GameEngine.Domain.Combats;

/// <summary>A free innate ability, one authored branch, then its optional final talent.</summary>
public readonly record struct CombatTalentProgression
{
    public const int StatPercentPerPoint = 10;

    public CombatTalentProgression(int branchSize, int branchRank, bool finalUnlocked = false, int heroicPoints = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(branchSize);
        ArgumentOutOfRangeException.ThrowIfNegative(branchRank);
        if (branchRank > branchSize || (finalUnlocked && (branchSize == 0 || branchRank != branchSize)))
            throw new ArgumentOutOfRangeException(nameof(branchRank), "Unlock the whole branch before its final talent.");
        if (heroicPoints < 0 || (heroicPoints > 0 && !finalUnlocked))
            throw new ArgumentException("Unlock the final talent before the heroic talents.", nameof(heroicPoints));
        HeroicPoints = heroicPoints;
        BranchSize = branchSize;
        BranchRank = branchRank;
        FinalUnlocked = finalUnlocked;
    }

    public int BranchSize { get; }
    public int BranchRank { get; }
    public bool FinalUnlocked { get; }
    public int HeroicPoints { get; }
    public bool HeroicUnlocked => HeroicPoints > 0;
    private int StandardPoints => BranchRank + (FinalUnlocked ? 1 : 0);
    public int Points => StandardPoints + HeroicPoints;
    public int Level => 1 + Points;
    public int StatBonusPercent => StatPercentPerPoint * StandardPoints;

    public static int Scale(int value, int percent)
        => value == int.MaxValue ? value : (int)Math.Round(value * (1m + percent / 100m), MidpointRounding.AwayFromZero);
}
