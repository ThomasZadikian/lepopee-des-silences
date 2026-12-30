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
            ?value.EstimatedHealingPercent is not null ? healing+" % PV max" : healing.ToString() : "—");
        string heal=value?.EstimatedHealingPercent is decimal percent?Percent(percent)+" PV max"
            :value?.EstimatedHealing is int flat?flat+" PV":"";
        string estimate=value?.EstimatedDamage is int damage
            ?$"Dégâts estimés : {damage}"+(value.Hits>1?$" ({value.Hits} coups)":"")
                +(heal==""?"":" · Soin : "+heal)
            :heal!=""?"Soins estimés : "+heal:"Dégâts estimés : —";
        return ["Puissance de base : "+power,estimate];
    }
}
