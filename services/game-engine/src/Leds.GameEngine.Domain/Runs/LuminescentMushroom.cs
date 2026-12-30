using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Runs;

/// <summary>Combat-only harvested consumable, using the canonical status.</summary>
public static class LuminescentMushroom
{
    public const string Key="item.intro.luminescent-mushroom";
    public static string EffectLabel=>$"Inflige Ébloui à un ennemi : précision des attaques réduite de {CampaignStatusCatalog.DazzledPenalty} % pendant {CampaignStatusCatalog.DazzledTurns} tours.";
    public static RunItem Create()=>RunItem.Create(Key,"Champignon luminescent",
        "Un champignon qui émet une intense lueur bleutée.",
        RunItemType.Consumable,RunItemRarity.Common,1,RunItemEffectType.Dazzled,CampaignStatusCatalog.DazzledPenalty,
        isUsableInCombat:true,isUsableOutsideCombat:false,maxStack:1);
    public static void Apply(TacticalCombat battle,Combatant actor,Combatant target,RunItem item)
    {
        if(item.EffectType!=RunItemEffectType.Dazzled||target.IsDefeated)return;
        target.ReplaceStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Dazzled,battle.StatusClockFor(target.Id.Value),
            actor.Id.Value,item.DisplayName,actor.DisplayName));
    }
}
