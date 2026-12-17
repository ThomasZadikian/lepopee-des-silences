namespace Leds.GameEngine.Application.DevTools;

/// <summary>Recipes for the catalog-free calibration fights. These values never become permanent unlocks.</summary>
public sealed record DeveloperTrainingSetup(
    IReadOnlyList<DeveloperTrainingEnemy?>? Enemies,
    string? HeroTalent = null,
    bool ReinforcedParty = false, int? HeroicRank = null);

public sealed record DeveloperTrainingEnemy(string Kind, int Level, string Rarity, string? Branch = null);
