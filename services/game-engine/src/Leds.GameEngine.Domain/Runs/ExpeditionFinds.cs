namespace Leds.GameEngine.Domain.Runs;
public static class ExpeditionFinds
{
    public const string ManaHerbKey="item.intro.mana-herb";
    public const string ManaHerbEffect="Restaure 15 PM à un allié.";
    public static RunItem CreateManaHerb()=>RunItem.Create(ManaHerbKey,"Herbe de mana",
        "Une herbe pâle qui aide à retrouver ses forces magiques.",RunItemType.Consumable,RunItemRarity.Common,
        1,RunItemEffectType.ManaRestore,15,isUsableInCombat:true,isUsableOutsideCombat:true,maxStack:1);
}
