import type { RunTalentNodeDto, RunTalentSlotDto, RunTalentTreeDto } from '../types/runTypes';

export const visibleRings = 10;
export const ringCenter = { x: 300, y: 250 };
export const ringRadius = (index: number) => 64 + 18.5 * index;

export function ringPoint(index: number, slot: number, total: number) {
  const angle = (-90 + index * 36 + slot * 360 / Math.max(1, total)) * Math.PI / 180;
  const radius = ringRadius(index);
  return { x: ringCenter.x + Math.cos(angle) * radius, y: ringCenter.y + Math.sin(angle) * radius };
}

export function heroicNodes(tree: RunTalentTreeDto): RunTalentNodeDto[] {
  return tree.heroic ? [tree.heroic, ...(tree.heroicContinuation ?? [])] : [];
}

/** The server is authoritative; this returns the valid prefix of a draft after an edit. */
export function validDraft(tree: RunTalentTreeDto, keys: Iterable<string>): string[] {
  const candidates = new Set(keys);
  const accepted: string[] = [];
  for (const ring of tree.rings) {
    const choice = ring.find(slot => candidates.has(slot.talent.key) && slot.requires.every(key => accepted.includes(key)));
    if (!choice) return accepted;
    accepted.push(choice.talent.key);
  }
  if (!tree.capstone || !candidates.has(tree.capstone.key)) return accepted;
  accepted.push(tree.capstone.key);
  for (const node of heroicNodes(tree)) {
    if (!candidates.has(node.key)) break;
    accepted.push(node.key);
  }
  return accepted;
}

export function slotLock(rings: RunTalentSlotDto[][], selected: ReadonlySet<string>, ring: number, slot: RunTalentSlotDto) {
  const missing = slot.requires.filter(key => !selected.has(key));
  if (missing.length) {
    const names = missing.map(key => rings.flat().find(other => other.talent.key === key)?.talent.name ?? key);
    return `Requiert ${names.join(' et ')}.`;
  }
  if (ring > 0 && !rings.slice(0, ring).every(row => row.some(other => selected.has(other.talent.key))))
    return ring === 1 ? 'Équipe d’abord un talent sur l’anneau précédent.'
      : `Équipe d’abord un talent sur chacun des ${ring} anneaux précédents.`;
  return null;
}
