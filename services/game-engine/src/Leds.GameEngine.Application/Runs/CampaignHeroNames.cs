namespace Leds.GameEngine.Application.Runs;

/// <summary>Story display names. Definition keys and the player's saved first name remain independent.</summary>
public static class CampaignHeroNames
{
    private const string Surname = " Hisore";

    public static string Display(string key, string name) => key.ToLowerInvariant() switch
    {
        "character.mina" => "Mina Omoncul",
        "character.thomas" => "Satyr Omoncul",
        "character.mane" => "Hizumi Mastore",
        "character.player.self" or "player.self" or "archetype.porteur" => WithSurname(name),
        _ => name,
    };

    private static string WithSurname(string name)
    {
        var firstName = string.IsNullOrWhiteSpace(name) ? "Le Porteur" : name.Trim();
        if (firstName.EndsWith(Surname, StringComparison.OrdinalIgnoreCase))
            firstName = firstName[..^Surname.Length];
        return firstName + Surname;
    }
}
