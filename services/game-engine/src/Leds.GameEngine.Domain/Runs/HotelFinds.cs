namespace Leds.GameEngine.Domain.Runs;

/// <summary>Authored consumable in the No'Ooluth hotel. Absolute points, not
/// percentages: the same definition is used in exploration and SideBattle.</summary>
public static class HotelFinds
{
    public const string AppleKey="item.noooluth.apple";
    public const int AppleVitality=CampaignConsumableBalance.AppleHealth,AppleMana=CampaignConsumableBalance.AppleMana,CrystalShards=15;
    public static string AppleEffect=>$"Restaure {AppleVitality} PV et {AppleMana} PM à un allié vivant.";
    public static RunItem CreateApple()=>RunItem.Create(AppleKey,"Pomme","Un fruit mûr à la peau rouge, récolté dans la forêt.",
        RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.HealAndManaRestoreFlat,AppleVitality,
        isUsableInCombat:true,isUsableOutsideCombat:true,maxStack:1);
    // Secondary magnitude is canonical for the authored definition; legacy
    // item snapshots carry one numeric magnitude and retain their schema.
    public static int FlatMana(RunItem item)=>item.DefinitionKey==AppleKey&&item.EffectType==RunItemEffectType.HealAndManaRestoreFlat?(item.EffectAmount==20?5:AppleMana):0;
}
