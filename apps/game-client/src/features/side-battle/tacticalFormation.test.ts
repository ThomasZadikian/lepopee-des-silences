import { describe, expect, it } from 'vitest';
import type { Fighter } from './battle';
import { fighterPosition, projectFormation } from './formation';
import { formationMotion, sampleFormationMotion } from './tacticalFormation';

const unit = (id: string, slot: number, rank: Fighter['rank'] = 'middle', side: Fighter['side'] = 'ally'): Fighter =>
  ({ id, name: id, side, rank, slot, figure: side === 'ally' ? 'mina' : 'porteur-plateau', hp: 100, maxHp: 100 });
const a = unit('a', 0), b = unit('b', 1), c = unit('c', 2, 'back'), d = unit('d', 3, 'back');
const party = [a, b, c, d], aspect = 16 / 9;

describe('rank formations', () => {
  it('reflows both ranks after a move and stays stable under initiative reorder', () => {
    const next = party.map(fighter => fighter.id === a.id ? { ...fighter, rank: 'back' as const } : fighter);
    expect(party[0]!.rank).toBe('middle');
    const before = projectFormation(party, aspect);
    const after = projectFormation(next, aspect);
    expect(projectFormation([...next].reverse(), aspect)).toEqual(after);
    for (const id of ['a','b','c','d']) expect(after[id]!.feet).not.toBe(before[id]!.feet);
    expect(fighterPosition(party, b).z).toBeLessThan(fighterPosition(party, a).z);
  });

  it('uses the same 420 ms eased interpolation for all fighters and continues from an interrupted position', () => {
    const next = party.map(fighter => fighter.id === a.id ? { ...fighter, rank: 'back' as const } : fighter);
    const motion = formationMotion(party, next, 200);
    expect(Object.keys(sampleFormationMotion(motion, 200))).toHaveLength(4);
    const mid = sampleFormationMotion(motion, 410);
    const first = sampleFormationMotion(motion, 200);
    for (const id of Object.keys(first)) expect(mid[id]!.z).toBeCloseTo(first[id]!.z / 2);
    expect(sampleFormationMotion(motion, 620)).toEqual({});
    const reversed = formationMotion(next, party, 410, motion);
    const pos = (list: Fighter[], id: string) => fighterPosition(list, list.find(f => f.id === id)!);
    for (const id of Object.keys(first))
      expect(pos(party, id).x + sampleFormationMotion(reversed, 410)[id]!.x)
        .toBeCloseTo(pos(next, id).x + mid[id]!.x);
  });

  it('reflows the surviving rank after a KO', () => {
    const reduced = party.map(f => f.id === a.id ? { ...f, hp: 0 } : f);
    expect(projectFormation(reduced, aspect).b!.feet).not.toBe(projectFormation(party, aspect).b!.feet);
  });
});
