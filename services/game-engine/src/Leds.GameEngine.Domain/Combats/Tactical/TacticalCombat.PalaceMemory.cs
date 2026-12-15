using Leds.GameEngine.Domain.Runs;

namespace Leds.GameEngine.Domain.Combats.Tactical;

public sealed partial class TacticalCombat
{
    private bool _palaceObservesFormation;
    public PalaceMemoryState PalaceMemoryAtStart { get; private set; }
    public int PalaceFormationActions { get; private set; }
    public int PalaceGroupedFrontActions { get; private set; }

    public void BindPalaceMemory(bool observesFormation, PalaceMemoryState memory)
    {
        _palaceObservesFormation = observesFormation;
        PalaceMemoryAtStart = observesFormation ? memory : PalaceMemoryState.Listening;
    }

    public void RestorePalaceFormationSamples(int actions, int groupedFront)
    {
        if (actions < 0 || groupedFront < 0 || actions < groupedFront)
            throw new ArgumentOutOfRangeException(nameof(groupedFront));
        PalaceFormationActions = actions;
        PalaceGroupedFrontActions = groupedFront;
    }

    private void ObservePalaceFormation(Combatant actor, SideBattleRank? destination)
    {
        if (!_palaceObservesFormation || actor.Side != CombatantSide.Player
            || actor.IsDefeated || actor.IsActivationBlocked) return;
        PalaceFormationActions++;
        if (Allies.Count(ally => !ally.IsDefeated
            && (ally == actor && destination is { } rank ? rank : RankOf(ally)) == SideBattleRank.Front) >= 2)
            PalaceGroupedFrontActions++;
    }
}
