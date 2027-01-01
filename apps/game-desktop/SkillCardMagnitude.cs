using Leds.GameEngine.Application.Combats.Dtos;
using System.Globalization;

/// <summary>One French formatting policy shared by all native spell cards.
/// An estimate is per recipient, before defense, affinity, guard and chance.</summary>
internal static class SkillCardMagnitude
{
    static string Percent(decimal amount)=>amount.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"))+" %";
    internal static string[] Lines(SkillMagnitudeDto? value)
    {
        string power=value?.BasePower?.ToString()??(value?.BaseHealingPower is int healing
            ?value.EstimatedHealingPercent is not null ? healing+" % PV max" : healing.ToString() : value?.BaseGuardPower?.ToString()??"—");
        string heal=value?.EstimatedHealingPercent is decimal percent?Percent(percent)+" PV max"
            :value?.EstimatedHealing is int flat?flat+" PV":"";
        string estimate=value?.EstimatedDamage is int damage
            ?$"Dégâts estimés : {damage}"+(value.EstimatedDamageMax is int max?$"–{max}":"")+(value.MaxHits is int maxHits?$" ({value.Hits}–{maxHits} coups)":value.Hits>1?$" ({value.Hits} coups)":"")
                +(heal==""?"":" · Soin : "+heal)
            :heal!=""?"Soins estimés : "+heal:"Dégâts estimés : —";
        if(value?.EstimatedGuard is int guard)estimate=value.EstimatedDamage.HasValue?estimate+" · Garde : "+guard:"Garde estimée : "+guard;
        return ["Puissance de base : "+power,estimate];
    }
}
