import type { Fighter } from './battle';
import { fighterPosition, type StageOffsets } from './formation';
import { rankSlideMs } from './rankBoard';
import type { CombatRank } from './ranks';

export function rankMovePreview(fighters: readonly Fighter[], id: string, destination: CombatRank,
  legal: readonly CombatRank[]) {
  const unit = fighters.find(fighter => fighter.id === id);
  if (!unit?.hp || unit.rank === destination || !legal.includes(destination)) return null;
  return fighters.map(fighter => fighter.id === id ? { ...fighter, rank: destination } : fighter);
}

type FormationMotion = { start: number; offsets: StageOffsets };
export function sampleFormationMotion(motion: FormationMotion | undefined, now: number): StageOffsets {
  if (!motion) return {};
  const t = Math.max(0, Math.min(1, (now - motion.start) / rankSlideMs));
  if (t === 1) return {};
  const settle = 1 - t * t * (3 - 2 * t);
  return Object.fromEntries(Object.entries(motion.offsets).map(([id, offset]) =>
    [id, { x: offset.x * settle, z: offset.z * settle }]));
}

export function formationMotion(before: readonly Fighter[], after: readonly Fighter[], now: number,
  previous?: FormationMotion): FormationMotion | undefined {
  const old = new Map(before.map(f => [f.id, f]));
  const inFlight = sampleFormationMotion(previous, now);
  const offsets = Object.fromEntries(after.flatMap(f => {
    const was = old.get(f.id);
    if (!was) return [];
    const from = fighterPosition(before, was), to = fighterPosition(after, f);
    const dx = from.x - to.x, dz = from.z - to.z;
    if (Math.abs(dx) + Math.abs(dz) < .00001) {
      return inFlight[f.id] ? [[f.id, inFlight[f.id]]] : [];
    }
    return [[f.id, { x: dx + (inFlight[f.id]?.x ?? 0), z: dz + (inFlight[f.id]?.z ?? 0) }]];
  }));
  return Object.keys(offsets).length ? { start: now, offsets } : undefined;
}

// Don't restart a slide when only PV totals, effects or initiative change.
export function formationKey(fighters: readonly Fighter[]) {
  return fighters.map(f => JSON.stringify([f.id, f.side, f.rank, f.slot, f.hp > 0, Boolean(f.isBoss)])).sort((a, b) => a.localeCompare(b) || (a < b ? -1 : Number(a > b))).join('|');
}
