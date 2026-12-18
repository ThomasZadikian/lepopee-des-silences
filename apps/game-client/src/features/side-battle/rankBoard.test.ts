import { describe, expect, it } from 'vitest';
import { makeBattleFixture } from './battle.fixture';
import { fieldOfView, projectFormation } from './formation';
import { rankAxis, rankDepth, referenceFeet } from './rankBoard';
import { combatRanks } from './ranks';

const { fighters } = makeBattleFixture();
const enemies = fighters.filter(unit => unit.side === 'enemy');

describe('couloir ouvert du combat', () => {
  it('moves each front line out of the centre without changing its logical rank', () => {
    const line = fighters.filter((unit, index) => index === 0 || index === 4)
      .map(unit => ({ ...unit, rank: 'front' as const }));
    const [left, right] = line.map(unit => {
      const p = referenceFeet(line, unit);
      const oldX = rankAxis(unit.rank, p.y, unit.side);
      expect(Math.abs(p.x - oldX)).toBeCloseTo(55, 10);
      expect(p.x < oldX).toBe(unit.side === 'ally');
      return p.x;
    });
    expect(right! - left!).toBeGreaterThan(440);
  });

  it('stages a three-enemy rank at least 100 reference pixels apart in depth, boss in the middle', () => {
    for (const rank of combatRanks) {
      const group = enemies.map((unit, i) => ({ ...unit, rank, isBoss: i === 0 }));
      const seats = group.map(unit => referenceFeet(group, unit)).sort((a, b) => a.y - b.y);
      expect(referenceFeet(group, group[0]!).y).toBe(rankDepth(505));
      expect(seats[1]!.y - seats[0]!.y).toBeGreaterThan(100);
      expect(seats[2]!.y - seats[1]!.y).toBeGreaterThan(100);
      expect(seats[2]!.x - seats[0]!.x).toBeGreaterThan(100);
    }
  });

  it('breaks the flat line of a full three-rank enemy formation, not that of a solo encounter', () => {
    const group = enemies.map((unit, i) => ({ ...unit, rank: combatRanks[i]!, isBoss: false }));
    const slots = group.map(unit => referenceFeet(group, unit));
    expect(new Set(slots.map(point => point.y)).size).toBe(3);
    expect(slots[0]!.y - slots[1]!.y).toBeGreaterThan(75);
    expect(slots[2]!.y - slots[1]!.y).toBeGreaterThan(50);
    expect(referenceFeet([group[1]!], group[1]!).y).toBe(rankDepth(520));
  });

  it('keeps actors and the widest painted figures inside the frame without reframing for a rank change or KO', () => {
    const line = fighters.map(unit => ({ ...unit, rank: 'back' as const }));
    for (const aspect of [4 / 3, 16 / 9, 2, 21 / 9]) {
      const fit = fieldOfView(aspect, line, true);
      expect(fieldOfView(aspect, line.map(unit => ({ ...unit, rank: 'front', hp: 0 })), true)).toBe(fit);
      const anchors = projectFormation(line, aspect, undefined, undefined, true);
      for (const point of Object.values(anchors)) {
        // Keep enough width for the short focus shot, not just the static view.
        expect(point.x - point.width! / 2).toBeGreaterThan(2);
        expect(point.x + point.width! / 2).toBeLessThan(98);
      }
    }
  });
});
