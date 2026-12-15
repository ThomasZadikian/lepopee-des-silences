using Leds.GameEngine.Domain.Combats.Tactical;

namespace Leds.GameEngine.Domain.Runs;

/// <summary>A run-local, observable state machine. No hidden rolls or stat modifiers.</summary>
public enum PalaceMemoryState { Listening, NoticingFront, RemembersFront }

public static class PalaceCombatMemory
{
    public static PalaceMemoryState Advance(PalaceMemoryState state, TacticalCombat combat)
    {
        if (combat.PalaceFormationActions < 2) return state;

        // A conditional Markov transition: only the current posture and the
        // latest settled fight matter. A mixed/split formation weakens the memory.
        var crowded = combat.PalaceGroupedFrontActions > combat.PalaceFormationActions / 2;
        return (state, crowded) switch
        {
            (PalaceMemoryState.Listening, true) => PalaceMemoryState.NoticingFront,
            (PalaceMemoryState.NoticingFront, true) => PalaceMemoryState.RemembersFront,
            (PalaceMemoryState.RemembersFront, false) => PalaceMemoryState.NoticingFront,
            (PalaceMemoryState.NoticingFront, false) => PalaceMemoryState.Listening,
            _ => state,
        };
    }
}
