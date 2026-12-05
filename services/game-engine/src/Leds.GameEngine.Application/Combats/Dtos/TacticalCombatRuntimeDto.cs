using Leds.GameEngine.Application.Combats.Effects;
using Leds.GameEngine.Application.Combats.Tactical;
using Leds.GameEngine.Domain.Combats;
using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Application.Combats.Dtos;

/// <summary>Un combattant tactique : son état, plus la case qu'il tient.</summary>
public sealed record TacticalCombatantRuntimeDto(
    CombatantRuntimeDto Combatant,
    int X,
    int Y,
    bool HasMoved,
    bool HasActed,
    int MovementBudget,
    string Facing,
    IReadOnlyDictionary<string, int> SkillCooldowns,
    string? Rank = null,
    int? Slot = null);

/// <summary>
/// Le terrain une fois la salle vidée de ses nœuds : reliefs et trous, rien d'autre.
/// </summary>
/// <remarks>
/// <c>Walkable</c> et <c>Elevation</c> sont plats et rangés en row-major (<c>y * Width + x</c>),
/// même convention que <c>RoomGridDto</c> côté exploration — le client sait déjà les lire.
/// </remarks>
public sealed record TacticalBattlefieldDto(
    int Width,
    int Height,
    IReadOnlyList<int> Elevation,
    IReadOnlyList<bool> Walkable,
    /// <summary>
    /// La case appartient-elle à la salle ? Distinct de <c>Walkable</c> : une case du vide et
    /// une case encombrée sont toutes deux infranchissables, mais seule la seconde porte un
    /// obstacle à peindre.
    /// </summary>
    IReadOnlyList<bool> Floor);

/// <summary>
/// L'état d'un combat tactique tel que le client doit l'afficher.
/// </summary>
/// <remarks>
/// Expose le terrain, les positions et l'ordre d'initiative annoncé à l'avance.
/// </remarks>
public sealed record TacticalCombatRuntimeDto(
    Guid Id,
    string Status,
    int RoundNumber,
    Guid? ActiveCombatantId,
    IReadOnlyList<Guid> InitiativeOrder,
    TacticalBattlefieldDto Battlefield,
    IReadOnlyCollection<TacticalCombatantRuntimeDto> Allies,
    IReadOnlyCollection<TacticalCombatantRuntimeDto> Enemies,
    IReadOnlyCollection<CombatUsableItemDto> UsableBattleItems,
    IReadOnlyCollection<string> UsedOnceSkillKeys,
    TacticalEscapeDto? Escape,
    string RiskTier,
    string Mode = "tactical")
{
    public static TacticalCombatRuntimeDto FromDomain(
        TacticalCombat combat,
        IReadOnlyCollection<CombatUsableItemDto>? usableItems = null)
    {
        ArgumentNullException.ThrowIfNull(combat);

        var field = combat.Battlefield;
        var elevation = new int[field.Width * field.Height];
        var walkable = new bool[field.Width * field.Height];
        var floor = new bool[field.Width * field.Height];

        for (var y = 0; y < field.Height; y++)
        {
            for (var x = 0; x < field.Width; x++)
            {
                var cell = new GridPosition(x, y);
                var index = (y * field.Width) + x;
                walkable[index] = field.IsWalkable(cell);
                floor[index] = field.IsFloor(cell);
                // Toute case de la salle porte son relief, obstacle compris : un éboulis se
                // peint sur la tuile qui le supporte, pas au niveau zéro.
                elevation[index] = floor[index] ? field.ElevationAt(cell) : 0;
            }
        }

        var sideBattle = field.IsSideBattle;
        var activeAlly = combat.Allies.FirstOrDefault(c => c.Id.Value == combat.ActiveCombatantId && !c.IsDefeated);
        var items = usableItems ?? [];
        return new TacticalCombatRuntimeDto(
            Id: combat.Id.Value,
            Status: combat.Status.ToString(),
            RoundNumber: combat.RoundNumber,
            ActiveCombatantId: combat.ActiveCombatantId,
            InitiativeOrder: combat.InitiativeOrder,
            Battlefield: new TacticalBattlefieldDto(
                field.Width, field.Height, elevation, walkable, floor),
            Allies: [.. combat.Allies.Select(c => Project(combat, c))],
            Enemies: [.. combat.Enemies.Select(c => Project(combat, c))],
            UsableBattleItems: sideBattle
                ? [.. items.Select(item => ProjectItem(combat, activeAlly, item))]
                : items,
            UsedOnceSkillKeys: [.. combat.UsedOnceSkillKeys],
            Escape: combat.EscapePosition is { } exit
                && (!sideBattle || (activeAlly is not null && combat.RankOf(activeAlly) == SideBattleRank.Back))
                ? new TacticalEscapeDto(exit.X, exit.Y)
                : null,
            RiskTier: combat.RiskTier.ToString(),
            Mode: sideBattle ? "side" : "tactical");
    }

    private static TacticalCombatantRuntimeDto Project(
        TacticalCombat combat, Domain.Combats.Combatant combatant)
    {
        var position = combat.PositionOf(combatant.Id.Value);
        var turn = combat.TurnStateOf(combatant.Id.Value);

        var runtime = CombatantRuntimeDto.FromDomain(combatant, combat.CurrentTick, combat.EmotionalAffinityMatrix);
        var sideBattle = combat.Battlefield.IsSideBattle;
        if (sideBattle)
        {
            var targets = combatant.Skills.ToDictionary(skill => skill.Key, skill => skill);
            runtime = runtime with
            {
                Skills = [.. runtime.Skills.Select(skill => ProjectSkill(combat, combatant, targets[skill.Key], skill))]
            };
        }

        return new TacticalCombatantRuntimeDto(
            Combatant: runtime,
            X: position.X,
            Y: position.Y,
            HasMoved: turn.HasMoved,
            HasActed: turn.HasActed,
            MovementBudget: TacticalMovement.BudgetFor(combatant.HasTacticalSlow
                ? Math.Max(1, combatant.EffectiveMovement / 2)
                : combatant.EffectiveMovement),
            Facing: combat.FacingOf(combatant.Id.Value).ToString(),
            SkillCooldowns: combat.CooldownsOf(combatant.Id.Value),
            Rank: sideBattle ? SideBattleRanks.WireName(combat.RankOf(combatant)) : null,
            Slot: sideBattle ? position.Y : null);
    }

    private static CombatantSkillRuntimeDto ProjectSkill(
        TacticalCombat combat, Combatant actor, CombatantSkill skill, CombatantSkillRuntimeDto dto)
    {
        if (!IsSkillAvailable(combat, actor, skill))
            return dto with { LegalTargetIds = [] };

        var targets = SideBattleTargeting.LegalCenters(combat, actor, skill).ToArray();
        // Only the active allied actor's predictions are used. Don't inflate every
        // response with forecasts for skills the player cannot select on this turn.
        var forecasts = combat.ActiveCombatantId == actor.Id.Value && actor.Side == CombatantSide.Player
            ? targets.Select(target => CombatSkillEffectResolver.PreviewTarget(combat, actor, skill, target))
                .OfType<TacticalTargetPreviewDto>().ToArray()
            : [];
        return dto with
        {
            LegalTargetIds = [.. targets.Select(target => target.Id.Value)],
            TargetPreviews = forecasts.Length == 0 ? null : forecasts
        };
    }

    private static CombatUsableItemDto ProjectItem(TacticalCombat combat, Combatant? actor, CombatUsableItemDto item)
    {
        var targetIds = ItemTargets(combat, actor, item);
        if (actor is null || item.EffectType is not ("Heal" or "HealPercent"
            or "ConditionalHealOrPoison" or "HealPercentAndCleanseDot" or "HealPercentAndSilence"
            or "HealPercentAndEvasion" or "HealAndManaRestorePercent" or "RevivePercent"))
            return item with { LegalTargetIds = targetIds };

        return item with
        {
            LegalTargetIds = targetIds,
            TargetPreviews = [.. combat.Allies.Where(target => targetIds.Contains(target.Id.Value)).Select(target =>
            {
                var healing = item.EffectType == "RevivePercent"
                    ? CombatHealingMath.ForRevive(target, item.EffectAmount)
                    : CombatHealingMath.ForItem(target, item.EffectAmount, actor.EffectiveHealingBonusPercent,
                        percentage: item.EffectType != "Heal");
                return new TacticalTargetPreviewDto(target.Id.Value, "Heal",
                    Math.Min(target.MaxVitality - target.CurrentVitality, healing));
            })]
        };
    }

    private static bool IsSkillAvailable(TacticalCombat combat, Combatant actor, CombatantSkill skill)
    {
        if (actor.IsDefeated || combat.Status != CombatStatus.Active
            || (combat.ActiveCombatantId == actor.Id.Value && combat.TurnStateOf(actor.Id.Value).HasActed)
            || combat.RemainingCooldown(actor.Id.Value, skill.Key) > 0
            || (TacticalSkillProfile.For(skill).OncePerCombat && combat.HasUsedOnceSkill(skill.Key))
            || string.Equals(skill.Key, combat.ForgottenSkillKey, StringComparison.OrdinalIgnoreCase)
            || (combat.NextActionRestrictedToBasicAttack
                && !string.Equals(skill.Key, "skill.basic.strike", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return !combat.TapisPropreEnabled || actor.HasActedThisCombat
            || !string.Equals(skill.SkillType, "Damage", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyCollection<Guid> ItemTargets(
        TacticalCombat combat, Combatant? actor, CombatUsableItemDto item)
    {
        if (actor is null || combat.Status != CombatStatus.Active
            || combat.TurnStateOf(actor.Id.Value).HasActed || combat.NextActionRestrictedToBasicAttack)
            return [];

        var allies = combat.Allies;
        var enemies = combat.Enemies.Where(enemy => !enemy.IsDefeated).ToArray();
        if (TacticalEquipmentAbilityCatalog.TryResolve(combat, actor.Id.Value, item.ItemId, out var ability))
        {
            return ability.BehaviorCode switch
            {
                "tactical-temporal-slow" => [actor.Id.Value],
                "tactical-extend-periodic-duration" => [.. enemies.Where(e => e.StatusEffects.Any(
                    effect => effect.Kind == Domain.Combats.StatusEffects.StatusEffectKind.DamageOverTime)).Select(e => e.Id.Value)],
                "tactical-mind-control" when enemies.Length >= 2 => [.. enemies.Select(e => e.Id.Value)],
                _ => []
            };
        }

        if (item.EffectType == "RevivePercent")
            return [.. allies.Where(ally => ally.IsDefeated && !combat.CannotRevive.Contains(ally.Id.Value)).Select(ally => ally.Id.Value)];

        return [.. allies.Where(ally => !ally.IsDefeated
            && (item.TargetingType != "Self" || ally.Id == actor.Id)).Select(ally => ally.Id.Value)];
    }

}

public sealed record TacticalEscapeDto(int X, int Y);
