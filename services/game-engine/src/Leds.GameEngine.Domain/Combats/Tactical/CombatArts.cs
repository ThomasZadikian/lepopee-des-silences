using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

/// <summary>Domain mechanics of the four narrative Arts. Uses existing turn clocks and
/// formation rules without adding talents or borrowing their effects.</summary>
public static class CombatArts
{
    public const string VeilStatus = "art.status.voile";
    public const string VeilSkill = "art.combat.voile";
    public const string AnalyseSkill = "art.combat.analyse";
    public const string TelekinesisSkill = "art.combat.telekinesie";
    public const string SoothingSkill = "art.combat.apaisement";
    public const string Advance = "advance", Repel = "repel";
    private const int VeilPercent = 5, VeilTurns = 3;

    public static bool IsArt(string? skillKey) => skillKey is VeilSkill or AnalyseSkill or TelekinesisSkill or SoothingSkill;

    public static string CasterUseKey(Guid casterId) => $"art-invocation:{casterId:N}";
    public static bool HasUsed(TacticalCombat battle, Combatant actor) => battle.HasUsedOnceSkill(CasterUseKey(actor.Id.Value));
    public static void MarkUsed(TacticalCombat battle, Combatant actor) => battle.MarkOnceSkillUsed(CasterUseKey(actor.Id.Value));

    public static void ApplyVeil(TacticalCombat battle, Combatant actor)
    {
        foreach (var target in battle.Allies.Where(ally => !ally.IsDefeated))
            target.ReplaceStatusEffect(CombatStatusEffect.Create(VeilStatus, "À travers le voile",
                StatusEffectKind.StatModifier, battle.StatusClockFor(target.Id.Value),
                VeilTurns * CombatTime.TicksPerTurn + 1, magnitude: VeilPercent,
                stat: CombatStat.IncomingDamageReductionPercent, sourceCombatantId: actor.Id.Value,
                sourceActionName: "À travers le voile", sourceCasterName: actor.DisplayName));
    }

    /// <summary>All ordinary incoming damage, including guard, DoT and special strikes,
    /// is reduced exactly once at the final damage boundary. PV costs are not damage.</summary>
    public static int ReduceIncomingDamage(Combatant defender, int amount) =>
        amount <= 0 || !defender.StatusEffects.Any(effect=>effect.Key==VeilStatus)
            ? amount
            : (int)Math.Round(amount * (100m - VeilPercent) / 100m, MidpointRounding.AwayFromZero);

    internal static void ExpireAfterActivation(TacticalCombat battle, Combatant holder)
    {
        var clock = battle.StatusClockFor(holder.Id.Value);
        var veil = holder.StatusEffects.FirstOrDefault(e=>e.Key==VeilStatus);
        if(veil is not null && clock>=veil.ExpiresAtTick-1)
            holder.RemoveStatusEffect(VeilStatus);
    }

    // One whole negative effect is removed, not an arbitrary number of its stacks.
    // The application supplies the same polarity contract as the dossier.
    public static CombatStatusEffect? NegativeStatus(Combatant target, Func<CombatStatusEffect,bool> isNegative) =>
        target.StatusEffects.FirstOrDefault(effect =>
            effect.Key is not (Combatant.EquipmentEvasionKey or Combatant.PriestessBlessingKey or VeilStatus) &&
            !TacticalCombat.IsPrivateWatcherMarker(effect.Key) && !ManeTalents.IsPrivateStatus(effect.Key) && !PorteurEarthTalents.IsTalentCounter(effect.Key) && effect.Key!=MinaDarkTalents.MarkKey &&
            isNegative(effect));

    public static int SoothingHeal(Combatant target) =>
        Math.Min(target.MaxVitality-target.CurrentVitality,
            Math.Max(1,(int)Math.Round(target.MaxVitality*.05m,MidpointRounding.AwayFromZero)));

    public static void Soothe(TacticalCombat battle, Combatant target, Func<CombatStatusEffect,bool> isNegative)
    {
        if(target.IsDefeated||!battle.Allies.Contains(target))throw new InvalidOperationException("Apaisement : cible invalide.");
        if(NegativeStatus(target,isNegative) is { } negative)target.RemoveStatusEffect(negative.Key);
        int heal=SoothingHeal(target);
        if(heal>0&&!battle.HealingBlocked)target.ApplyHeal(heal);
    }
}
