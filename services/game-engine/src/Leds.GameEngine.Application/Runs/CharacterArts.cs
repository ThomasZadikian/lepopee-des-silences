namespace Leds.GameEngine.Application.Runs;

/// <summary>An Art is a character-owned faculty of the world of the Pèlerin,
/// independent of the talent tree or a skill's physical/magical damage category.
/// The two optional bindings identify a future contextual implementation, not
/// an action granted by this definition.</summary>
public sealed record CharacterArtDefinition(string Key,string OwnerDefinitionKey,string Name,
    string? CombatSkillKey=null,string? ExplorationActionKey=null);

public static class CharacterArts
{
    // Deliberately empty during the introduction. Membership is not an unlock.
    private static readonly IReadOnlyList<CharacterArtDefinition> Definitions =
        Array.AsReadOnly(Array.Empty<CharacterArtDefinition>());

    public static string CanonicalOwner(string key) => key.ToLowerInvariant() switch
    {
        "character.player.self" or "player.self" or "archetype.porteur" or "porteur" => "character.player.self",
        "mina" => "character.mina",
        "thomas" => "character.thomas",
        "mane" => "character.mane",
        var other => other
    };

    // Explicit, not inferred from side, visual, magic damage, or residence in a room.
    public static bool IsEligible(string definitionKey) => CanonicalOwner(definitionKey) is
        "character.player.self" or "character.mina" or "character.thomas" or "character.mane";

    public static bool CanAccess(string definitionKey,bool introduced)
        => introduced && IsEligible(definitionKey);

    public static IReadOnlyList<CharacterArtDefinition> For(string definitionKey)
    {
        if(!IsEligible(definitionKey))return [];
        // At most one Art per character, regardless of how many contextual uses it has.
        var art=Definitions.SingleOrDefault(a=>a.OwnerDefinitionKey==CanonicalOwner(definitionKey));
        return art==null?[]:[art];
    }

    public static bool IsCombatArt(string ownerDefinitionKey,string skillKey) =>
        For(ownerDefinitionKey).Any(a=>a.CombatSkillKey!=null&&a.CombatSkillKey==skillKey);
}
