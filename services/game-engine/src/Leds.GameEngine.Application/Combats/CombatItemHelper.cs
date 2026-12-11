using Leds.GameEngine.Application.Combats.Dtos;
using Leds.GameEngine.Domain.Runs;
using Leds.GameEngine.Domain.Combats.Tactical;
using Leds.GameEngine.Application.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats;

public static class CombatItemHelper
{
    public static bool ConsumablesBlockedByPalaceLaw(Run run) =>
        run.GetActiveModifiers(RunModifierType.ConsumablesRestrictedInCombat).Count > 0;

    /// <summary>
    /// Projette les objets de run utilisables en combat vers leurs DTOs.
    /// Appelé par tout handler tactique qui retourne l'inventaire partagé.
    /// </summary>
    public static IReadOnlyCollection<CombatUsableItemDto> GetUsableBattleItems(Run run)
    {
        if (ConsumablesBlockedByPalaceLaw(run))
            return [];

        return run.RunItems
            .Where(i => i.CanConsumeInCombat)
            .Select(i => new CombatUsableItemDto(
                i.Id.Value,
                i.DefinitionKey,
                i.DisplayName,
                i.EffectType.ToString(),
                i.EffectAmount,
                i.Quantity,
                i.BattleTargetingType,
                i.TacticalAreaShape))
            .ToArray();
    }

    public static IReadOnlyCollection<CombatUsableItemDto> GetUsableBattleItems(
        Run run,
        TacticalCombat combat) =>
        GetUsableBattleItems(run)
            .Concat(TacticalEquipmentAbilityCatalog.GetUsable(combat))
            .ToArray();
}
