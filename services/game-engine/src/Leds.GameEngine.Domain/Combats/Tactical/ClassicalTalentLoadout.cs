namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Filter an already validated selection to the stable keys a combat kit understands.</summary>
internal static class ClassicalTalentLoadout
{
    internal const int TechniqueRequiredPoints = 4;
    internal const int FinalRequiredPoints = 5;

    internal static string[] Read(IReadOnlyCollection<string> selected, IReadOnlySet<string> knownKeys) =>
        selected.Where(knownKeys.Contains).Distinct(StringComparer.Ordinal).ToArray();
}
