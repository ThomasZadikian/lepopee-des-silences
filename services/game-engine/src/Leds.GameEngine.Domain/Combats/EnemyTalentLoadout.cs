using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Combats;

/// <summary>The selected enemy build, captured once for this encounter.</summary>
public sealed record EnemyTalentLoadout(
    int BranchSize, int BranchRank, bool FinalUnlocked, string? BranchName,
    SideBattleRank InitialRank, IReadOnlyList<EnemyTalentEntry> Entries, int HeroicPoints = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public CombatTalentProgression Progression => new(BranchSize, BranchRank, FinalUnlocked, HeroicPoints);
}

public sealed record EnemyTalentEntry(string Name, string Detail, string Kind);
