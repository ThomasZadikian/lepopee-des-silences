import { describe, expect, it } from 'vitest';
import { HALL_DOOR_THRESHOLD_Y, HALL_VANISHING_POINT, hallCameraFor, hallRoutePath, projectHallStop } from './hallPerspective';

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

  it('derives progressively closer and bounded views from confirmed stop coordinates', () => {
    expect(hallCameraFor()).toEqual({ scale: 1, drift: 0 });
    const levels = [0, 1, 2, 3].map(row => hallCameraFor({ row, x: 50 }).scale);
    expect(levels).toEqual([1.12, 1.25, 1.4, 1.55]);
    expect(hallCameraFor({ row: 0, x: 9 }).drift).toBe(4);
    expect(hallCameraFor({ row: 42, x: 95 })).toEqual({ scale: 1.55, drift: -4 });
  });

  it('leaves room for five events and advances on all six depths', () => {
    const widths = [6, 5, 3, 4, 4, 2];
    const stops = widths.map((width, row) => projectHallStop(0, width, row, 5));
    const scales = stops.map(({ x }, row) => hallCameraFor({ row, x }, 5).scale);
    expect(scales[0]).toBeGreaterThan(1);
    expect(scales.at(-1)).toBe(1.55);
    for (let i = 1; i < scales.length; i++) expect(scales[i]! - scales[i - 1]!).toBeGreaterThan(.07);
    for (let i = 1; i < 5; i++) expect(stops[i - 1]!.y - stops[i]!.y).toBeGreaterThan(6);
    expect(stops[4]!.y - HALL_DOOR_THRESHOLD_Y).toBeGreaterThan(5);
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
