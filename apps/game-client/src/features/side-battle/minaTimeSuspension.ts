import type { Fighter } from './battle';
import type { BattleAnchors } from './formation';

const worldStop = 'mina.world.stop';
export const isTimeSuspended = (fighter: Fighter) => fighter.hp > 0
  && Boolean(fighter.otherEffects?.some(effect => effect.key === worldStop && effect.kind === 'Stun'));

// Consume replay snapshots, not the cast targets and not an independent duration.
// Mina's extended range has the same key but is not a Stun.
export function thawedByReplay(before: readonly Fighter[], after: readonly Fighter[]) {
  const held = new Set(before.filter(isTimeSuspended).map(fighter => fighter.id));
  return after.filter(fighter => fighter.hp > 0 && held.has(fighter.id) && !isTimeSuspended(fighter)).map(fighter => fighter.id);
}

export function timeSuspensionGeometry(source: BattleAnchors[string]) {
  const x = Math.max(310, Math.min(690, 500 + (source.groundX * 10 - 500) * .28));
  const y = Math.max(193, Math.min(258, source.y * 6 + 4));
  const floor = Math.max(345, Math.min(515, source.feet * 6));
  const depth = Math.max(.80, Math.min(1.11, source.fxScale ?? 1));
  return { x, y, floor, depth, width: 250 * depth, height: 7 * depth };
}

/** Pause only the marked unit's idle clock; contact, formation and replay clocks continue. */
export function createSuspensionClock() {
  const values = new Map<string, { started?: number; heldMs: number }>();
  return {
    at(fighter: Fighter, now: number) {
      let state = values.get(fighter.id);
      if (isTimeSuspended(fighter)) {
        if (!state) values.set(fighter.id, state = { heldMs: 0 });
        state.started ??= now;
      } else if (state?.started != null) {
        state.heldMs += Math.max(0, now - state.started);
        state.started = undefined;
      }
      return (state?.started ?? now) - (state?.heldMs ?? 0);
    },
    retain(fighters: readonly Fighter[]) {
      const living = new Set(fighters.filter(fighter => fighter.hp > 0).map(fighter => fighter.id));
      for (const id of values.keys()) if (!living.has(id)) values.delete(id);
    },
  };
}
