namespace Leds.Catalog.Domain.Npcs;

/// <summary>Base sheets for the original Hall companions, before equipment or combat modifiers.</summary>
public static class HallStarterRoster
{
    public sealed record Entry(string Slug, string Name, string Register, CompanionKitSpec Stats);

    public static IReadOnlyList<Entry> Create() =>
    [
        new("mina", "Mina", "Folie", new CompanionKitSpec(85, 13, 7, 0, 13, 13, 5, 85, 0, [], 9, 8)),
        new("thomas", "Thomas", "Silence", new CompanionKitSpec(110, 15, 12, 3, 8, 8, 2, 65, 0, [], 12, 10)),
        new("mane", "Mané", "Rupture", new CompanionKitSpec(80, 10, 7, 0, 12, 12, 6, 100, 0, [], 15, 11)),
    ];
}
