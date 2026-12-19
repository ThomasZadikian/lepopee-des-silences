import { describe, expect, it } from 'vitest';
import profile from '../../../assets/hall-diorama/hall.spatial.1.json';
import { isHallSpatialWalkable, HALL_SPATIAL_DESTINATIONS, HALL_SPATIAL_ENTRY } from './hallSpatialNavigation';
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
    expect(Object.keys(profile.anchors)).toHaveLength(HALL_SPATIAL_DESTINATIONS.length);
    for (const target of HALL_SPATIAL_DESTINATIONS) {
      const cell = profile.anchors[target.id as keyof typeof profile.anchors];
      expect(target.point).toEqual(center(cell[0]!, cell[1]!));
    }
  });
});
