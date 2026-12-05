import { describe, expect, it } from 'vitest';
import { HALL_VANISHING_POINT, hallRoutePath, projectHallStop } from './hallPerspective';

describe('Perspective du Hall', () => {
  it('narrows and reduces miniatures toward the same centered vanishing point', () => {
    const near = projectHallStop(0, 6, 0, 3);
    const middle = projectHallStop(0, 6, 1, 3);
    const far = projectHallStop(0, 6, 3, 3);
    expect(near.x).toBeLessThan(middle.x);
    expect(middle.x).toBeLessThan(far.x);
    expect(far.x).toBeLessThan(HALL_VANISHING_POINT.x);
    expect(near.y).toBeGreaterThan(middle.y);
    expect(middle.y).toBeGreaterThan(far.y);
    expect(far.y).toBeGreaterThan(HALL_VANISHING_POINT.y);
    expect(far.miniatureScale).toBeLessThan(middle.miniatureScale);
    expect(middle.miniatureScale).toBeLessThan(near.miniatureScale);
    expect(projectHallStop(5, 6, 3, 3).x + far.x).toBeCloseTo(100);
  });

  it('keeps every highlighted path anchored to the same projected stop as its target', () => {
    const from = projectHallStop(1, 6, 0, 3);
    const to = projectHallStop(4, 5, 1, 3);
    const path = hallRoutePath(from, to);
    expect(path.startsWith(`M ${from.x} ${from.y} C `)).toBe(true);
    expect(path.endsWith(` ${to.x} ${to.y}`)).toBe(true);
    expect(hallRoutePath({ x: 50, y: 90 }, { x: 50, y: 77 })).toMatch(/^M 50 90 C 50 .+, 50 .+, 50 77$/);
  });
});
