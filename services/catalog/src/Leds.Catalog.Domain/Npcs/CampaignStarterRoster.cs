namespace Leds.Catalog.Domain.Npcs;

/// <summary>Base sheets for campaign companions, before equipment or combat modifiers.</summary>
public static class CampaignStarterRoster
{
    public sealed record Entry(string Slug, string Name, string Register, CompanionKitSpec Stats);

    public static IReadOnlyList<Entry> Create() =>
    [
        new("mina", "Mina", "Folie", new CompanionKitSpec(920, 145, 85, 0, 92, 92, 4, 320, 0, [], 80, 98)),
        new("thomas", "Thomas", "Silence", new CompanionKitSpec(800, 80, 70, 0, 99, 99, 1, 370, 0, [], 160, 91)),
        new("mane", "Mané", "Rupture", new CompanionKitSpec(1000, 55, 60, 0, 100, 100, 2, 400, 0, [], 140, 145)),
    ];
}
