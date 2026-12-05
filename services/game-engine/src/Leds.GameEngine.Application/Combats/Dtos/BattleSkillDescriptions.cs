using Leds.GameEngine.Application.Catalog;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Catalog text for the skills available in this encounter only.</summary>
public static class BattleSkillDescriptions
{
    public static IReadOnlyDictionary<string, string>? FromCatalog(
        IEnumerable<CatalogSkillDefinition> definitions, IEnumerable<string> encounterKeys)
    {
        var permitted = encounterKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in definitions)
        {
            if (permitted.Contains(definition.Key) && !string.IsNullOrWhiteSpace(definition.Description))
                descriptions.TryAdd(definition.Key.ToLowerInvariant(), definition.Description.Trim());
        }
        return descriptions.Count == 0 ? null : descriptions;
    }
}
