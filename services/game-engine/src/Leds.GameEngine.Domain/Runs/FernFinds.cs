namespace Leds.GameEngine.Domain.Runs;

/// <summary>Prologue-only loot. It does not grant the Palace starter kit.</summary>
public static class FernFinds
{
    public const string OldRingKey = "item.intro.old-ring";
    // Fixed prologue reward, specialized in maximum vitality.
    public const int OldRingVitalityBonus = CampaignConsumableBalance.OldRingHealth;
    public static string OldRingEffect => $"+{OldRingVitalityBonus} PV maximum";
    public static RunItem CreateOldRing() => RunItem.Create(OldRingKey, "Vieille bague",
        "Un anneau de bronze terni par le temps.", RunItemType.Equipment, RunItemRarity.Common,
        1, RunItemEffectType.None, 0, category:"Equipment", usageMode:"Equip",
        lifecycle:"RuntimeRunOnly", isUsableInCombat:false, isUsableOutsideCombat:false);
}
