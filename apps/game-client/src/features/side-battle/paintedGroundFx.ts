// Both Sentinel warnings use the same painted floor effect; the event owns
// the number of marked ranks, not the artwork.
export function sentinelFloorPhase(key?: string | null): 'mark' | 'release' | undefined {
  switch (key) {
    case 'skill.hall.sentinel.seal':
    case 'skill.hall.sentinel.gate':
      return 'mark';
    case 'skill.hall.sentinel.seal.release':
    case 'skill.hall.sentinel.gate.release':
      return 'release';
  }
}
