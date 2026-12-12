import type { RunTalentNodeDto, RunTalentSlotDto, RunTalentTreeDto } from '../types/runTypes';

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
    return ring === 1 ? 'Équipe d’abord un talent au rang précédent.'
      : `Équipe d’abord un talent à chacun des ${ring} rangs précédents.`;
  return null;
}
