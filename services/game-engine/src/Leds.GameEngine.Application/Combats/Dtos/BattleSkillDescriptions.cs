using Leds.GameEngine.Application.Catalog;
using System.Text.RegularExpressions;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Catalog text for the skills available in this encounter only.</summary>
public static class BattleSkillDescriptions
{
    // Older catalog and talent entries redundantly included the raw base
    // value. Keep effect percentages, duration and conditional behavior.
    public static string WithoutBasePower(string description, int? basePower = null)
    {
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        description = Regex.Replace(description, @"\s*\(\s*puissance(?: de base)?\s+\d+(?:[,.]\d+)?\s*\)", "", options);
        description = Regex.Replace(description, @"(?:^|,\s*|\s+de\s+|\s+)puissance(?: de base)?\s+\d+(?:[,.]\d+)?\b", "", options);
        if (basePower is > 0)
        {
            // Remove an explicit direct base-power amount only when it matches
            // the authoritative base. A duration, percentage or periodic amount
            // (including "3 dégâts par tour") is not a base-power disclosure.
            var pattern = $@"\b(inflige(?:r)?|cause|occasionne)\s+{basePower}\s+(?:points?\s+de\s+)?d[ée]gâts\b(?!\s+(?:(?:physiques?|magiques?)\s+)?(?:par|chaque)\s+tour)";
            description = Regex.Replace(description, pattern, "$1 des dégâts", options);
        }
        return description.Trim();
    }

    public static IReadOnlyDictionary<string, string>? FromCatalog(
        IEnumerable<CatalogSkillDefinition> definitions, IEnumerable<string> encounterKeys)
    {
        var permitted = encounterKeys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var descriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var definition in definitions)
        {
            if (permitted.Contains(definition.Key) && !string.IsNullOrWhiteSpace(definition.Description))
                descriptions.TryAdd(definition.Key.ToLowerInvariant(), WithoutBasePower(definition.Description.Trim(), definition.SkillType=="Damage" ? definition.BasePower : null));
        }
        return descriptions.Count == 0 ? null : descriptions;
    }
}
