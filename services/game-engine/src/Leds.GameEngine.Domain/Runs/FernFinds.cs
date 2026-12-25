namespace Leds.GameEngine.Domain.Runs;

/// <summary>Prologue-only loot. It does not grant the Palace starter kit.</summary>
public static class FernFinds
{
    public const string OldRingKey = "item.intro.old-ring";
    // Bague du Palais commune: +10 maximum Vitality; prologue ring: two less.
    public const int OldRingVitalityBonus = 8;
    public const string OldRingEffect = "+8 PV maximum";
    public static RunItem CreateOldRing() => RunItem.Create(OldRingKey, "Vieille bague",
        "Un anneau de bronze terni par le temps.", RunItemType.Equipment, RunItemRarity.Common,
        1, RunItemEffectType.None, 0, category:"Equipment", usageMode:"Equip",
        lifecycle:"RuntimeRunOnly", isUsableInCombat:false, isUsableOutsideCombat:false);
}
