
namespace Leds.GameEngine.Domain.Runs;

public static class FolieFinds
{
    public const string FragmentKey = "item.intro.bioluminescent-fragment";
    public const string OldKey = "item.intro.old-wooden-key";
    public const string FragmentEffect = "Aveugle un ennemi pendant un tour. Sa prochaine attaque rate obligatoirement.";

    public static RunItem CreateFragment() => RunItem.Create(FragmentKey, "Fragment bioluminescent",
        "Un fragment diffusant une pâle lueur bleutée.",
        RunItemType.Consumable, RunItemRarity.Common, 1, RunItemEffectType.Blind, 1,
        isUsableInCombat: true, isUsableOutsideCombat: false, maxStack: 1);

    public static RunItem CreateKey() => RunItem.Create(OldKey, "Vieille clé",
        "Une vieille clé rouillée en bois.", RunItemType.Consumable, RunItemRarity.Common, 1,
        RunItemEffectType.None, 0, isUsableInCombat: false, isUsableOutsideCombat: false, maxStack: 1);

    public static string? EffectLabel(RunItem item) => item.DefinitionKey switch
    {
        FragmentKey => FragmentEffect,
        OldKey => "Objet de découverte",
        _ => null
    };
}
