using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.StatusEffects;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Runs;

/// <summary>The prologue's authored runic consumables, sharing normal combat rules.</summary>
public static class EngravedStones
{
    public const string RedKey = "item.intro.engraved-stone-red";
    public const string BlueKey = "item.intro.engraved-stone-blue";
    public const string GreenKey = "item.intro.engraved-stone-green";
    public const string RedStatus = "item.status.engraved-stone-red";
    public const string BlueStatus = "item.status.engraved-stone-blue";
    public const int DurationTurns = 3;
    public const string RedEffect = "Augmente l’attaque de 10 % pendant 3 tours.";
    public const string BlueEffect = "Réduit les dégâts magiques subis de 5 % pendant 3 tours.";
    public const int GreenAmount=CampaignConsumableBalance.GreenStone;
    public static string GreenEffect=>$"Restaure {GreenAmount} PV à l’ensemble du groupe.";

    public static RunItem CreateRed() => RunItem.Create(RedKey, "Pierre gravée rouge",
        "Une pierre runique sur laquelle a été gravé un sceau à la teinte rougeoyante.",
        RunItemType.Consumable, RunItemRarity.Common, 1, RunItemEffectType.AttackPowerBuff, 10,
        isUsableInCombat: true, isUsableOutsideCombat: false, maxStack: 1);

    public static RunItem CreateBlue() => RunItem.Create(BlueKey, "Pierre gravée bleue",
        "Une pierre runique sur laquelle a été gravé un sceau à la teinte bleutée.",
        RunItemType.Consumable, RunItemRarity.Common, 1, RunItemEffectType.MagicDamageReductionBuff, 5,
        isUsableInCombat: true, isUsableOutsideCombat: false, maxStack: 1);

    public static RunItem CreateGreen() => RunItem.Create(GreenKey, "Pierre gravée verte",
        "Une pierre runique sur laquelle a été gravé un sceau à la teinte verdoyante.",
        RunItemType.Consumable, RunItemRarity.Common, 1, RunItemEffectType.Heal, GreenAmount,
        isUsableInCombat: true, isUsableOutsideCombat: true, maxStack: 1, tacticalAreaShape: "Map");

    public static string? EffectLabel(RunItem item) => item.IsGroupHeal ? $"Restaure {item.EffectAmount} PV à l’ensemble du groupe." : item.EffectType switch
    {
        RunItemEffectType.AttackPowerBuff => RedEffect,
        RunItemEffectType.MagicDamageReductionBuff => BlueEffect,
        _ => null
    };

    // Refresh on re-use, never exceed the authored magnitude by stacking copies.
    // The target's own clock, not the caster's or the global round, governs the duration.
    public static void Apply(TacticalCombat battle, Combatant actor, Combatant target, RunItem item)
    {
        var red = item.EffectType == RunItemEffectType.AttackPowerBuff;
        var effect = CombatStatusEffect.Create(red ? RedStatus : BlueStatus,
            red ? "Attaque renforcée" : "Protection magique", StatusEffectKind.StatModifier,
            battle.StatusClockFor(target.Id.Value), DurationTurns * CombatTime.TicksPerTurn + 1,
            magnitude: item.EffectAmount, stat: red ? CombatStat.AttackPower : CombatStat.MagicDamageReduction,
            isMagnitudePercentOfBaseStat: red, sourceCombatantId: actor.Id.Value,
            sourceActionName: item.DisplayName, sourceCasterName: actor.DisplayName);
        target.ReplaceStatusEffect(effect);
    }

    // Expire at the end of the last recipient turn, not before that turn's action.
    internal static void ExpireAfterActivation(TacticalCombat battle, Combatant holder)
    {
        var clock = battle.StatusClockFor(holder.Id.Value);
        foreach (var effect in holder.StatusEffects.Where(effect => IsStatus(effect.Key)
            && clock >= effect.ExpiresAtTick - 1).ToArray())
            holder.RemoveStatusEffect(effect.Key);
    }

    public static bool IsStatus(string key) => key is RedStatus or BlueStatus;
}
