using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    // Encounter-scoped flags travel through the existing persisted trigger keys.
    // They describe permissions already granted by the Run, not reusable skills.
    private const string TrayHelpCombat = "encounter.hall.cracked-tray.help";
    private const string TrayWatchCombat = "encounter.hall.cracked-tray.watch";
    private const string TrayReportCombat = "encounter.hall.cracked-tray.report";
    private const string TrayReportSpent = "encounter.hall.cracked-tray.report.spent";

    internal bool HallCrackedTrayWatchApplied => _usedOnceSkillKeys.Contains(TrayWatchCombat);
    internal bool HallCrackedTrayReportApplied => _usedOnceSkillKeys.Contains(TrayReportCombat);

    private static bool IsCrackedTrayMajordome(Combatant actor) =>
        actor.Side == CombatantSide.Enemy && actor.SourceDefinitionKey == ButlerKey;

    private void ApplyHallCrackedTrayPreparation(bool help, bool watch, bool report)
    {
        if (_enemies.Any(IsHallHimlit))
            return;

        if (help)
            _usedOnceSkillKeys.Add(TrayHelpCombat);

        if (!_enemies.Any(IsCrackedTrayMajordome))
            return;

        if (watch)
            _usedOnceSkillKeys.Add(TrayWatchCombat);
        if (report)
            _usedOnceSkillKeys.Add(TrayReportCombat);
    }

    private decimal HallCrackedTrayDamageMultiplier(Combatant source, Combatant target)
    {
        if (source.Side == CombatantSide.Player && target.Side == CombatantSide.Enemy
            && _usedOnceSkillKeys.Contains(TrayHelpCombat))
            return 1m + HallCrackedTrayEffects.HelpDamagePercent / 100m;

        if (target.Side == CombatantSide.Player && IsCrackedTrayMajordome(source)
            && HallCrackedTrayWatchApplied)
            return 1m - HallCrackedTrayEffects.WatchMajordomeReductionPercent / 100m;

        return 1m;
    }

    /// <summary>One actual escort eligible to take its first action, including a summoned one.</summary>
    public bool TryPassCrackedTrayEscortAction(Combatant actor) =>
        HallCrackedTrayReportApplied
        && actor.Side == CombatantSide.Enemy
        && actor.SourceDefinitionKey == PlateauDefinition
        && ActiveCombatantId == actor.Id.Value
        && _activationCounts.GetValueOrDefault(actor.Id.Value) == 1
        && _usedOnceSkillKeys.Add(TrayReportSpent);
}
