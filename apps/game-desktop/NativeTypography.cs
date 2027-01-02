// Canonical sizes on the 1672×941 logical canvas (Godot scales the viewport).
// Text hierarchy follows the compact dialogue and tracked-quest cards.
// Keep interaction hitboxes, line breaks and rendering geometry independent.
internal static class NativeTypography
{
    internal const int Badge=10, Shortcut=12, Compact=15, Body=17, Section=20, Title=24;

    // Adapter for historical layouts still supplying a nominal size to a
    // shared renderer. Quantize once at the renderer, avoiding arbitrary sizes
    // in the actual UI. Tiny icon-glyphs are intentionally preserved as badges.
    internal static int FromLegacy(int logicalSize)=>logicalSize switch
    {
        <=10=>Badge,
        <=13=>Shortcut,
        <=16=>Compact,
        <=22=>Body,
        <=27=>Section,
        _=>Title
    };

    // Canvas labels sometimes already receive a semantic level from a shared
    // renderer. Preserve those levels; miniature in-world badges keep geometry.
    internal static int Normalize(int size) =>
        size is Badge or Shortcut or Compact or Body or Section or Title || size < Badge
            ? size : FromLegacy(size);
    internal static int FitBelow(int size,int limit)
    {
        foreach(var level in new[]{Title,Section,Body,Compact,Shortcut})
            if(level<=size&&level<=limit)return level;
        return Math.Min(size,Shortcut);
    }

    // The title-screen identity/logo is decorative display typography;
    // floating impacts and world-map labels have their own fitted geometry.
    internal static void Verify()
    {
        if(!(Badge<Shortcut&&Shortcut<Compact&&Compact<Body&&Body<Section&&Section<Title)||
            FromLegacy(17)!=Body||FromLegacy(20)!=Body||FromLegacy(24)!=Section||
            FromLegacy(33)!=Title||FromLegacy(12)!=Shortcut||Normalize(20)!=Section||FitBelow(Title,19)!=Body)
            throw new InvalidOperationException("Hiérarchie typographique commune invalide.");
    }
}
