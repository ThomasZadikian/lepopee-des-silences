using Leds.GameEngine.Domain.Combats.StatusEffects;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    public const string ButlerKey = "canon.enemy.majordome";
    public const string ButlerBow = "skill.hall.butler.bow";
    public const string ButlerFearBow = "skill.hall.butler.bow-fear";
    public const string ButlerCall = "skill.hall.butler.call";
    public const string ButlerTea = "skill.hall.butler.tea";
    public const string ButlerTeaItem = "item.hall.butler-tea";
    private const string ButlerInspired = "hall.butler.inspired";
    private const string ButlerLoss = "hall.butler.loss";
    private const string ButlerExposure = "hall.butler.tea-exposure";

    public static bool IsHallButler(Combatant actor) =>
        actor.Side == CombatantSide.Enemy && actor.SourceDefinitionKey == ButlerKey && actor.EnemyTalents is not null;

    public static bool HasButlerTalent(Combatant actor, int rank) =>
        IsHallButler(actor) && actor.EnemyTalents!.BranchRank >= rank;

    private int OtherLivingEnemies(Combatant actor) =>
        _enemies.Count(unit => unit != actor && !unit.IsDefeated);

    public bool ButlerIsRankLocked(Combatant actor) => HasButlerTalent(actor, 4) && OtherLivingEnemies(actor) > 0;
    public int ButlerRoomStatBonus => 2 * (_watcherRoom?.Depth ?? 0);
    public int OpenEnemySlots => Math.Max(0, EnemyLimit - _enemies.Count(unit => !unit.IsDefeated));

    public bool TryAddButlerEscort(Combatant butler, Combatant reinforcement)
    {
        if (!_enemies.Contains(butler) || butler.IsDefeated || !HasButlerTalent(butler, 3)
            || reinforcement.Side != CombatantSide.Enemy || reinforcement.SourceDefinitionKey != PlateauDefinition
            || OpenEnemySlots == 0) return false;
        var occupied = _enemies.Where(unit => !unit.IsDefeated).Select(unit => PositionOf(unit.Id.Value).Slot).ToHashSet();
        var slot = Enumerable.Range(0, EnemyLimit).First(candidate => !occupied.Contains(candidate));
        _enemies.Add(reinforcement);
        _positions.Add(reinforcement.Id.Value, new(SideBattleRank.Middle, slot));
        _activationCounts.Add(reinforcement.Id.Value, 0);
        _lastActivationUsedMagic.Add(reinforcement.Id.Value, false);
        if (ButlerIsRankLocked(butler)) ChangeFormationRank(butler, SideBattleRank.Back);
        return true;
    }

    public void InspireButlerCamp(Combatant target, Combatant butler) =>
        ApplyWatcherStatus(target, butler, ButlerInspired, "Révérence", 15, 3);

    public void ApplyButlerTeaBuff(Combatant target, Combatant butler)
    {
        ApplyWatcherStatus(target, butler, "hall.butler.tea-physical", "Thé fortifiant · attaque physique", 10, 3,
            stat: StatusEffects.CombatStat.AttackPower, asPercent: true, action: "Un peu de thé ?");
        ApplyWatcherStatus(target, butler, "hall.butler.tea-magic", "Thé fortifiant · attaque magique", 10, 3,
            stat: StatusEffects.CombatStat.MagicAttack, asPercent: true, action: "Un peu de thé ?");
    }

    public void ApplyButlerTeaExposure(Combatant target, Combatant butler) =>
        ApplyWatcherStatus(target, butler, ButlerExposure, "Thé brûlant", 10, 3, action: "Un peu de thé ?");

    private void OnButlerEscortDefeated(Combatant defeated, List<ActivationTicks>? activationEvents)
    {
        if (defeated.Side != CombatantSide.Enemy || !defeated.IsDefeated) return;
        foreach (var butler in _enemies.Where(e => e != defeated && !e.IsDefeated && HasButlerTalent(e, 2)))
        {
            var once = $"hall.butler.death:{butler.Id.Value:N}:{defeated.Id.Value:N}";
            if (!_usedOnceSkillKeys.Add(once)) continue;
            var clock = StatusClockFor(butler.Id.Value);
            var before = activationEvents is null ? null : NonVitalityStatusSnapshot.Capture(butler, clock);
            ApplyWatcherStatus(butler, butler, ButlerLoss, "Entourage · dégâts reçus", 5, add: true);
            if (WatcherStatus(defeated, ButlerInspired)?.FirstStackSourceId == butler.Id.Value)
            {
                ApplyWatcherStatus(butler, butler, "hall.butler.loss-physical", "Entourage · attaque physique", 5,
                    add: true, stat: CombatStat.AttackPower, asPercent: true);
                ApplyWatcherStatus(butler, butler, "hall.butler.loss-magic", "Entourage · attaque magique", 5,
                    add: true, stat: CombatStat.MagicAttack, asPercent: true);
            }
            if (before is not null)
                activationEvents?.Add(new ActivationTicks(butler.Id.Value, butler.DisplayName, [],
                    NonVitalityEffectsAfter: NonVitalityStatusSnapshot.Capture(butler, clock), NonVitalityEffectsBefore: before));
        }
    }

    private bool ButlerWelcomeActive => _enemies.Any(e => IsHallButler(e) && e.EnemyTalents!.FinalUnlocked);

    public decimal ButlerOutgoingMultiplier(Combatant source) =>
        (1m + (WatcherStatus(source, ButlerInspired)?.Magnitude ?? 0) / 100m)
        * (source.Side == CombatantSide.Player && ButlerWelcomeActive ? 1.15m : 1m);

    public decimal ButlerIncomingMultiplier(Combatant target)
    {
        var entourage = HasButlerTalent(target, 2)
            ? (WatcherStatus(target, ButlerLoss)?.Magnitude ?? 0) - 15 * OtherLivingEnemies(target) : 0;
        return (1m + entourage / 100m)
            * (1m + (WatcherStatus(target, ButlerExposure)?.Magnitude ?? 0) / 100m)
            * (target.Side == CombatantSide.Player && ButlerWelcomeActive ? 1.25m : 1m);
    }

    public decimal ButlerDamageMultiplier(Combatant source, Combatant target) =>
        ButlerOutgoingMultiplier(source) * ButlerIncomingMultiplier(target) * HallCrackedTrayDamageMultiplier(source, target);
}
