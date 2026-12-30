using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;

namespace Leds.GameEngine.Domain.Runs;

/// <summary>Authored consumable obtained once from the third translated book.</summary>
public static class TempleLibraryFinds
{
    public const string HemlockKey="item.intro.hemlock-leaves";
    public const string HemlockEffect="Inflige Poison à un allié ou un ennemi : 7 % des PV maximum par tour pendant 5 tours. Cumulable sans renouveler la durée.";
    public static RunItem CreateHemlock()=>RunItem.Create(HemlockKey,"Feuilles de ciguë",
        "Une feuille séchée retrouvée entre les pages d’un ancien livre.",
        RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.Poison,7,
        isUsableInCombat:true,isUsableOutsideCombat:false,maxStack:1);
    public static void Apply(TacticalCombat battle,Combatant actor,Combatant target,RunItem item)
    {
        if(item.EffectType!=RunItemEffectType.Poison||target.IsDefeated)return;
        target.ApplyStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Poison,battle.StatusClockFor(target.Id.Value),actor.Id.Value,item.DisplayName,actor.DisplayName));
    }
}
