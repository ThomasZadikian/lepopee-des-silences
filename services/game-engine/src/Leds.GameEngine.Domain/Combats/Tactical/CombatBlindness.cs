using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>One missed attacking action, with a maximum duration of the
/// blinded unit’s next complete activation. No effect on periodic damage.</summary>
public static class CombatBlindness
{
    public const string Status = CampaignStatusCatalog.BlindKey;
    public const string Label = CampaignStatusCatalog.BlindLabel;
    public const string Detail = "La prochaine attaque rate obligatoirement pendant un tour.";

    public static void Apply(TacticalCombat battle, Combatant actor, Combatant target, string source)
    {
        target.ReplaceStatusEffect(CampaignStatusCatalog.Create(CampaignStatusCatalog.Blind,battle.StatusClockFor(target.Id.Value),
            actor.Id.Value,source,actor.DisplayName));
    }

    public static bool Consume(Combatant actor)
    {
        var effect = actor.StatusEffects.FirstOrDefault(e => e.Kind == StatusEffectKind.Blind);
        if (effect is null) return false;
        actor.RemoveStatusEffect(effect.Key);
        return true;
    }

    internal static void ExpireAfterActivation(TacticalCombat battle, Combatant actor)
    {
        var clock = battle.StatusClockFor(actor.Id.Value);
        foreach (var e in actor.StatusEffects.Where(e => e.Kind == StatusEffectKind.Blind &&
            clock >= e.ExpiresAtTick - 1).ToArray())
            actor.RemoveStatusEffect(e.Key);
    }
}
