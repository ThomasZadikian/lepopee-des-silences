import { describe, expect, it } from 'vitest';
import profile from '../../../assets/hall-diorama/hall.spatial.1.json';
import { findHallSpatialPath, isHallSpatialWalkable, HALL_SPATIAL_DESTINATIONS, HALL_SPATIAL_ENTRY } from './hallSpatialNavigation';
const center = (column: number, row: number) => ({
  x: profile.origin[0]! + (column + .5) * profile.cellSize,
  z: profile.origin[1]! + (row + .5) * profile.cellSize,
});
describe('the pinned Hall navigation profile', () => {
  it('matches the authored collision mask and the real client’s anchor coordinates', () => {
    expect(profile.rows).toHaveLength(profile.height);
    for (const [row, cells] of profile.rows.entries()) {
      expect(cells).toMatch(/^[.#]+$/);
      expect(cells).toHaveLength(profile.width);
      for (let column = 0; column < profile.width; column++) {
        if (isHallSpatialWalkable(center(column, row)) !== (cells[column] === '.')) {
          throw new Error(`Hall mask mismatch at ${column},${row}`);
        }
      }
    }
    expect(HALL_SPATIAL_ENTRY).toEqual(center(profile.entry[0]!, profile.entry[1]!));
    const interactions = ['servant', 'console', 'watcher', 'campfire', 'register', 'gate-post'] as const;
    expect(Object.keys(profile.anchors).sort()).toEqual([...HALL_SPATIAL_DESTINATIONS.map(target => target.id), ...interactions].sort());
    for (const target of HALL_SPATIAL_DESTINATIONS) {
      const cell = profile.anchors[target.id as keyof typeof profile.anchors];
      expect(target.point).toEqual(center(cell[0]!, cell[1]!));
    }
    const [servant, console, watcher, fire, register, post] = interactions.map(id => center(profile.anchors[id][0]!, profile.anchors[id][1]!));
    expect(findHallSpatialPath(HALL_SPATIAL_ENTRY, servant!)?.at(-1)).toEqual(servant);
    expect(findHallSpatialPath(servant!, console!)?.at(-1)).toEqual(console);
    expect(findHallSpatialPath(console!, servant!)?.at(-1)).toEqual(servant);
    expect(findHallSpatialPath(HALL_SPATIAL_ENTRY, watcher!)?.at(-1)).toEqual(watcher);
    expect(profile.anchors.campfire).toEqual([21, 44]);
    expect(findHallSpatialPath(HALL_SPATIAL_ENTRY, fire!)?.at(-1)).toEqual(fire);
    const threshold = HALL_SPATIAL_DESTINATIONS.find(point => point.id === 'threshold')!.point;
    const peaceRoute = [
      findHallSpatialPath(HALL_SPATIAL_ENTRY, register!),
      findHallSpatialPath(register!, post!),
      findHallSpatialPath(post!, threshold),
    ];
    expect(peaceRoute.map(path => path?.at(-1))).toEqual([register, post, threshold]);
    expect(peaceRoute.every(path => path?.every(point => Math.hypot(point.x - watcher!.x, point.z - watcher!.z) > 1.25))).toBe(true);
    const bypass = findHallSpatialPath(HALL_SPATIAL_ENTRY, threshold);
    expect(bypass?.every(point => Math.hypot(point.x - watcher!.x, point.z - watcher!.z) > 1.25)).toBe(true);
  });
});
