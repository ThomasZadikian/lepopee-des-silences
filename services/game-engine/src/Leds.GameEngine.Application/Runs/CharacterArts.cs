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

    // The limit counts successful invocations across all Arts of one fighter
    // in the same combat. A future progression rule can supply a larger limit.
    public const int CombatUsesPerCharacter=1;

    public static IReadOnlyList<CharacterArtDefinition> For(string definitionKey)
        => !IsEligible(definitionKey) ? [] :
            Definitions.Where(a=>a.OwnerDefinitionKey==CanonicalOwner(definitionKey)).ToArray();

    /// <summary>Rule contract for the future authoritative Art command.
    /// The caller must supply the acting fighter's used Art keys for THIS combat
    /// and the actual mana cost computed by the engine; previewing a target never records a use.</summary>
    public static bool CanUseInCombat(CharacterArtDefinition art,string ownerDefinitionKey,bool introduced,
        int currentMana,int manaCost,IReadOnlyCollection<string> usedArtKeys,int maximumUses=CombatUsesPerCharacter)
        => CanAccess(ownerDefinitionKey,introduced) && art.OwnerDefinitionKey==CanonicalOwner(ownerDefinitionKey)
            && !string.IsNullOrWhiteSpace(art.CombatSkillKey) && manaCost>0 && currentMana>=manaCost
            && maximumUses>0 && usedArtKeys.Count<maximumUses
            && !usedArtKeys.Contains(art.Key,StringComparer.Ordinal);

    /// <summary>Outside combat no per-encounter usage counter limits a character's own Art.
    /// Context and target validation will be supplied by the interaction rule.</summary>
    public static bool CanUseInExploration(CharacterArtDefinition art,string ownerDefinitionKey,bool introduced)
        => CanAccess(ownerDefinitionKey,introduced) && art.OwnerDefinitionKey==CanonicalOwner(ownerDefinitionKey)
            && !string.IsNullOrWhiteSpace(art.ExplorationActionKey);


    public static bool IsCombatArt(string ownerDefinitionKey,string skillKey) =>
        For(ownerDefinitionKey).Any(a=>a.CombatSkillKey!=null&&a.CombatSkillKey==skillKey);
}
