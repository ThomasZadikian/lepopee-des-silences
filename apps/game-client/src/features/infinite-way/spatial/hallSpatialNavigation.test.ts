import { describe, expect, it } from 'vitest';
import { HALL_DIORAMA_ENTRY } from '../hallDioramaLayout';
import { findHallSpatialPath, HALL_SPATIAL_DESTINATIONS, HALL_SPATIAL_ENTRY, isHallSpatialWalkable, type HallSpatialPoint } from './hallSpatialNavigation';

function assertSafePath(points: readonly HallSpatialPoint[]) {
  for (let i = 0; i < points.length; i++) {
    const curr = points[i]!;
    const prev = points[i - 1];
    expect(isHallSpatialWalkable(curr)).toBe(true);
    if (!prev) continue;
    expect(Math.max(Math.abs(prev.x - curr.x), Math.abs(prev.z - curr.z))).toBe(.375);
    if (prev.x !== curr.x && prev.z !== curr.z) {
      expect(isHallSpatialWalkable({ x: prev.x, z: curr.z })).toBe(true);
      expect(isHallSpatialWalkable({ x: curr.x, z: prev.z })).toBe(true);
    }
  }
}

describe('Hall spatial navigation', () => {
  it('quantizes the original diorama entry and accepts one-cell clicks without walking', () => {
    expect(Math.abs(HALL_SPATIAL_ENTRY.z - HALL_DIORAMA_ENTRY * 1.5)).toBeLessThan(.1875);
    expect(isHallSpatialWalkable(HALL_SPATIAL_ENTRY)).toBe(true);
    expect(findHallSpatialPath(HALL_SPATIAL_ENTRY, { x: 0, z: HALL_DIORAMA_ENTRY * 1.5 })).toEqual([HALL_SPATIAL_ENTRY]);
  });

  it.each([
    { x: 12, z: 0 }, { x: 0, z: 10 }, { x: -12, z: 0 }, { x: 0, z: -10 },
    { x: Number.NaN, z: 0 }, { x: 0, z: Number.POSITIVE_INFINITY },
    { x: 11.32, z: 2.64 }, { x: -11.32, z: -3.60 },
    { x: 10.47, z: -7.96 }, { x: -10.47, z: -7.96 },
    { x: 0, z: -9 }, { x: -11.28, z: 0 }, { x: 11.28, z: 0 },
  ])('refuses floor edges, scenery and invalid points at %o without moving the group', local => {
    const blocked = { x: local.x * 1.5, z: local.z * 1.5 };
    expect(isHallSpatialWalkable(blocked)).toBe(false);
    expect(findHallSpatialPath(HALL_SPATIAL_ENTRY, blocked)).toBeNull();
    expect(findHallSpatialPath(blocked, HALL_SPATIAL_ENTRY)).toBeNull();
  });

  it('finds safe deterministic paths in both directions between all proof targets', () => {
    const points = [HALL_SPATIAL_ENTRY, ...HALL_SPATIAL_DESTINATIONS.map(d => d.point)];
    for (const start of points) {
      for (const end of points) {
        const path = findHallSpatialPath(start, end);
        expect(path?.[0], JSON.stringify({ start, end })).toEqual(start);
        expect(path?.at(-1)).toEqual(end);
        expect(findHallSpatialPath(start, end)).toEqual(path);
        assertSafePath(path!);
      }
    }
  });

  it('walks around the foot of the stairs instead of cutting through the rear walkway', () => {
    const west = HALL_SPATIAL_DESTINATIONS.find(d => d.id === 'west-gallery')!.point;
    const east = HALL_SPATIAL_DESTINATIONS.find(d => d.id === 'east-gallery')!.point;
    expect(west.z).toBe(east.z);
    const path = findHallSpatialPath(west, east)!;
    expect(Math.max(...path.map(point => point.z))).toBeGreaterThanOrEqual(-7.875 * 1.5);
    const travelCost = path.slice(1).reduce((sum, point, i) => {
      const previous = path[i]!;
      return sum + (previous.x !== point.x && previous.z !== point.z ? 14 : 10);
    }, 0);
    expect(travelCost).toBeGreaterThan(10 * (east.x - west.x) / .375);
    assertSafePath(path);
  });

  it('chooses shorter diagonal routes on open marble', () => {
    const path = findHallSpatialPath({ x: .1875, z: 3.1875 }, { x: 1.6875, z: 1.6875 })!;
    expect(path).toHaveLength(5);
    assertSafePath(path);
  });
});
