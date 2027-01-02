namespace Leds.Catalog.Domain.CatalogContent;

/// <summary>Identifiers of the retired Hall/Palier catalogue, not the future Palace story.
/// </summary>
public static class RetiredPalaceContent
{
    private static bool Prefix(string key, string prefix) => key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    public static bool Enemy(string key) => Prefix(key, "canon.enemy.");
    public static bool Skill(string key) => Prefix(key, "canon.skill.") || Prefix(key, "skill.hall.");
    public static bool World(string? key) => string.Equals(key, "palais", StringComparison.OrdinalIgnoreCase);
    public static bool Room(string key, string? world = null) => World(world)
        || key.ToLowerInvariant() is "room.halldentree" or "room.palier" or "room.couloirs";
    public static bool Boss(string key, string? enemyDefinitionKey = null) =>
        (enemyDefinitionKey is not null && Enemy(enemyDefinitionKey))
        || key.ToLowerInvariant() is "boss.tome-ouvert" or "boss.final.himlit";
    public static bool Npc(string key) => Prefix(key, "npc.hall-starter-");
    public static bool Item(string key) => Prefix(key, "item.hall.") || Prefix(key, "item.palace-starter.")
        || key.ToLowerInvariant() is "item.palace-forge-shard" or "item.palace-chromatic-shard";
}
