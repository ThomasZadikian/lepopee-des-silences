namespace Leds.GameEngine.Domain.Runs;
public static class ExpeditionFinds
{
    public const string ManaHerbKey="item.intro.mana-herb";
    public const int ManaHerbAmount=CampaignConsumableBalance.ManaHerb;
    public static string ManaHerbEffect=>$"Restaure {ManaHerbAmount} PM à un allié.";
    public static RunItem CreateManaHerb()=>RunItem.Create(ManaHerbKey,"Herbe de mana",
        "Une herbe pâle qui aide à retrouver ses forces magiques.",RunItemType.Consumable,RunItemRarity.Common,
        1,RunItemEffectType.ManaRestore,ManaHerbAmount,isUsableInCombat:true,isUsableOutsideCombat:true,maxStack:1);
}
