using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Application.Runs;

/// <summary>An Art is a character-owned faculty of the world of the Pèlerin,
/// independent of the talent tree or a skill's physical/magical damage category.
/// Bindings identify contextual capabilities, not commands automatically granted
/// by the definition. The exploration map supplies compatible targets and actions,
/// and combat bindings are independent of their exploration applications.</summary>
public sealed record CharacterArtDefinition(string Key,string OwnerDefinitionKey,string Name,
    string? CombatSkillKey=null,string? ExplorationActionKey=null,string ExplorationDescription="",int ExplorationManaCost=0,bool ManaPerSecond=false,
    int CombatManaCost=0,string CombatDescription="",string? CombatName=null);

public static class CharacterArts
{
    // Membership is independent of narrative unlock, party recruitment,
    // map affordances and combat skill grants. Stable technical owner keys
    // survive display-name changes.
    private static readonly IReadOnlyList<CharacterArtDefinition> Definitions =
        Array.AsReadOnly(new CharacterArtDefinition[]
        {
            new("art.porteur.travers-le-voile","character.player.self","À travers le voile",
                CombatSkillKey:CombatArts.VeilSkill,ExplorationActionKey:"reveal-hidden",
                ExplorationDescription:"La lanterne révèle les traces de pas et les éléments invisibles à l’œil nu dans une zone autour du Porteur pendant 10 secondes. Recharge : 10 secondes. Aucun PM.",ExplorationManaCost:0, CombatManaCost:10,CombatDescription:"Réduit tous les dégâts subis par les alliés vivants de 5 % pendant 3 de leurs tours."),
            new("art.hizumi.apaisement","character.mane","Apaisement",
                CombatSkillKey:CombatArts.SoothingSkill,ExplorationActionKey:"calm-presence",
                ExplorationDescription:$"Apaise une créature ou un personnage. Peut soigner {CampaignConsumableBalance.FieldSootheHealth} PV à un allié choisi.",ExplorationManaCost:CampaignConsumableBalance.FieldSootheMana,CombatManaCost:7,CombatDescription:"Retire une altération négative et restaure 5 % des PV maximum d’un allié vivant."),
            new("art.mina.telekinesie","character.mina","Télékinésie",
                CombatSkillKey:CombatArts.TelekinesisSkill,ExplorationActionKey:"move-heavy-object",
                ExplorationDescription:"Mina envoie sa peluche déplacer des objets très lourds.",ExplorationManaCost:10,CombatManaCost:10,CombatDescription:"Avance ou repousse un ennemi vivant d’un rang valide."),
            new("art.satyr.erudition","character.thomas","Érudition",
                CombatSkillKey:CombatArts.AnalyseSkill,ExplorationActionKey:"read-ancient-text",
                ExplorationDescription:"Déchiffre les langues anciennes, les stèles et les éléments cryptés.",ExplorationManaCost:10,CombatManaCost:10,CombatDescription:"Analyse définitivement toutes les espèces ennemies présentes et donne 5 points de garde à Satyr. Les fiches restent accessibles dans les futures rencontres.",CombatName:"Analyse")
        });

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


    public static bool IsCombatArtKey(string? skillKey) => CombatArts.IsArt(skillKey);

    public static bool IsCombatArt(string ownerDefinitionKey,string skillKey) =>
        For(ownerDefinitionKey).Any(a=>a.CombatSkillKey!=null&&a.CombatSkillKey==skillKey);
}
