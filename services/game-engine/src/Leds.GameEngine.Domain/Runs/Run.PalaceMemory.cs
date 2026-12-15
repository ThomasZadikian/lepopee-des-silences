using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Runs;

public sealed partial class Run
{
    public bool PalaceMemoryAvailable => Mode == RunMode.Normal && CurrentRoom.IsEntranceHall;

    public PalaceMemoryState PalaceMemory => _runModifiers.FirstOrDefault(modifier =>
        modifier.Type == RunModifierType.PalaceCombatMemory && !modifier.IsConsumed)?.Value switch
    {
        (double)PalaceMemoryState.NoticingFront => PalaceMemoryState.NoticingFront,
        (double)PalaceMemoryState.RemembersFront => PalaceMemoryState.RemembersFront,
        _ => PalaceMemoryState.Listening,
    };

    private void RecordPalaceCombatMemory(TacticalCombat battle)
    {
        if (!PalaceMemoryAvailable) return;
        var current = PalaceMemory;
        var next = PalaceCombatMemory.Advance(current, battle);
        if (current == next) return;

        _runModifiers.RemoveAll(modifier => modifier.Type == RunModifierType.PalaceCombatMemory);
        if (next != PalaceMemoryState.Listening)
            AddRunModifier(RunModifier.Create(RunModifierType.PalaceCombatMemory, (int)next,
                RunModifierDuration.UntilRunEnds, "palace-memory", "palace-memory.formation", stackPolicy: "Replace"));
    }
}
