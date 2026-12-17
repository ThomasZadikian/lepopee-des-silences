import { describe, expect, it } from 'vitest';
import { atlasArrowTarget } from './talentAtlas';

describe('Nocturne Atlas keyboard geometry', () => {
  it('uses spatial directions on a heroic map that doubles back', () => {
    const points = Array.from({ length: 10 }, (_, rank) => ({
      x: (rank < 5 ? rank : 9 - rank) * 180, y: rank < 5 ? 100 : 280, rank, lane: 0,
    }));
    expect(atlasArrowTarget(points, points[2]!, 'ArrowDown', true)?.rank).toBe(7);
    expect(atlasArrowTarget(points, points[7]!, 'ArrowRight', true)?.rank).toBe(6);
    expect(atlasArrowTarget(points, points[7]!, 'ArrowLeft', true)?.rank).toBe(8);
    expect(atlasArrowTarget(points, points[7]!, 'ArrowUp', true)?.rank).toBe(2);
    expect(atlasArrowTarget(points, points[4]!, 'ArrowRight', true)).toBeUndefined();
  });

  it('does not land on reserved positions when navigating an incomplete classic rank', () => {
    const origin = { x: 120, y: 80, rank: 0, lane: 0 };
    const lower = { x: 120, y: 210, rank: 0, lane: 2 };
    const next = { x: 240, y: 100, rank: 1, lane: 0 };
    const points = [origin, lower, next];
    expect(atlasArrowTarget(points, origin, 'ArrowDown', false)).toBe(lower);
    expect(atlasArrowTarget(points, origin, 'ArrowRight', false)).toBe(next);
    expect(atlasArrowTarget(points, lower, 'ArrowRight', false)).toBeUndefined();
  });
});
