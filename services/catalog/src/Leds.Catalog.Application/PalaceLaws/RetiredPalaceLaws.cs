namespace Leds.Catalog.Application.PalaceLaws;

/// <summary>Retired campaign content, even if a stale definition still exists in storage.</summary>
internal static class RetiredPalaceLaws
{
    private static readonly HashSet<string> Keys = new(StringComparer.OrdinalIgnoreCase)
    {
        "law.presentations",
        "law.reflet",
        "law.oubli-partiel",
        "law.nom-retenu",
        "law.temoin",
        "law.abondance",
        "law.invitation",
        "law.impot-seuil",
        "law.preteur",
        "law.chandelle",
        "law.sanctuaire"
    };

    public static bool Contains(string key) => Keys.Contains(key.Trim());
}
