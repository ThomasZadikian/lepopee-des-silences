using Leds.Catalog.Domain.Errors;
using Leds.Catalog.Domain.Npcs;

namespace Leds.Catalog.Domain.Gameplay;

/// <summary>
/// Canonical Catalog-owned vocabulary for emotional registers. External contracts
/// use <see cref="EmotionalRegisterDefinition.Code"/> and never enum ordinals.
/// </summary>
public static class EmotionalRegisterCatalog
{
    public const string Version = "elemental-registers-2.0.0";

    private static readonly IReadOnlyList<EmotionalRegisterDefinition> Definitions =
    [
        new("neutral", "Neutre", "·", "oklch(0.62 0.02 272)", EmotionalRegister.Neutral),
        new("effroi", "Effroi", "✶", "oklch(0.81 0.16 18)", EmotionalRegister.Effroi, false),
        new("deni", "Déni", "◇", "oklch(0.86 0.131 78)", EmotionalRegister.Deni, false),
        new("melancolie", "Mélancolie", "❍", "oklch(0.83 0.116 248)", EmotionalRegister.Melancolie, false),
        new("rupture", "Rupture", "⟡", "oklch(0.81 0.16 38)", EmotionalRegister.Rupture, false),
        new("memoire", "Mémoire", "◈", "oklch(0.88 0.116 86)", EmotionalRegister.Memoire, false),
        new("silence", "Silence", "○", "oklch(0.83 0.02 272)", EmotionalRegister.Silence, false),
        new("folie", "Folie", "✳", "oklch(0.81 0.18 340)", EmotionalRegister.Folie, false),
        new("fire", "Feu", "▲", "oklch(0.78 0.18 35)", EmotionalRegister.Fire),
        new("water", "Eau", "◉", "oklch(0.80 0.13 226)", EmotionalRegister.Water),
        new("ice", "Glace", "❄", "oklch(0.86 0.09 204)", EmotionalRegister.Ice),
        new("lightning", "Foudre", "ϟ", "oklch(0.89 0.15 99)", EmotionalRegister.Lightning),
        new("earth", "Terre", "◆", "oklch(0.75 0.10 67)", EmotionalRegister.Earth),
        new("wind", "Vent", "≈", "oklch(0.85 0.12 154)", EmotionalRegister.Wind),
        new("light", "Lumière", "✦", "oklch(0.93 0.10 88)", EmotionalRegister.Light),
        new("darkness", "Ténèbres", "●", "oklch(0.76 0.15 306)", EmotionalRegister.Darkness)
    ];

    private static readonly IReadOnlyDictionary<string, EmotionalRegisterDefinition> ByCode =
        Definitions.ToDictionary(d => d.Code, StringComparer.OrdinalIgnoreCase);

    private static readonly IReadOnlyDictionary<EmotionalRegister, EmotionalRegisterDefinition> ByValue =
        Definitions.ToDictionary(d => d.Value);

    public static IReadOnlyList<EmotionalRegisterDefinition> All => Definitions;

    public static IReadOnlyList<EmotionalRegisterDefinition> Active =>
        Definitions.Where(d => d.IsActive).ToArray();

    public static EmotionalRegister Parse(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException("Emotional register is required.");

        var normalized = value.Trim();
        if (ByCode.TryGetValue(normalized, out var byCode))
            return byCode.Value;

        // Authoring may use enum-style names; every persisted/public value is normalized
        // back to the Catalog-owned stable code with CodeOf.
        var byName = Definitions.FirstOrDefault(d =>
            string.Equals(d.Value.ToString(), normalized, StringComparison.OrdinalIgnoreCase));

        return byName?.Value
            ?? throw new DomainException($"Unknown emotional register '{value}'.");
    }

    public static bool TryParse(string? value, out EmotionalRegister register)
    {
        try
        {
            register = Parse(value ?? string.Empty);
            return true;
        }
        catch (DomainException)
        {
            register = default;
            return false;
        }
    }

    public static string CodeOf(EmotionalRegister register) =>
        ByValue.TryGetValue(register, out var definition)
            ? definition.Code
            : throw new DomainException($"Unknown emotional register value '{register}'.");
}

public sealed record EmotionalRegisterDefinition(
    string Code,
    string DisplayName,
    string Glyph,
    string Color,
    EmotionalRegister Value,
    bool IsActive = true);
