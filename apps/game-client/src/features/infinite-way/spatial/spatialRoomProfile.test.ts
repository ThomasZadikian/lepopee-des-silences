import { describe, expect, it } from 'vitest';
import { HALL_ROOM_KEY } from '../hallDecor';
import { PALIER_ROOM_KEY } from '../palierRoomKey';
import { routeFor } from '../palace/choreography';
import { createHallSpatialParty } from './hallSpatialParty';
import { pointForHallSpatialCell, targetHallSpatialCell } from './hallSpatialPreviewApi';
import { explorationScale, spatialGeometryFor } from './spatialRoomProfile';

describe.each([
  [HALL_ROOM_KEY, 48, 40, 6359],
  [PALIER_ROOM_KEY, 32, 80 / 3, 5880],
] as const)('%s exploration distances', (key, width, depth, cells) => {
  const room = spatialGeometryFor(key)!;
  const palier = key === PALIER_ROOM_KEY;
  const scale = explorationScale(palier);
  it('aligns the world, walk mask and picking outside the original footprint', () => {
    expect(room.cellSize * room.width).toBeCloseTo(width);
    expect(room.cellSize * room.height).toBeCloseTo(depth);
    expect(scale * 24).toBeCloseTo(width);
    expect(scale * 20).toBeCloseTo(depth);
    let count = 0;
    for (const [row, line] of room.rows.entries()) {
      for (let column = 0; column < line.length; column++) {
        const point = pointForHallSpatialCell({column, row}, room);
        const hit = targetHallSpatialCell(point, room);
        if (hit && hit.column === column && hit.row === row && line[column] === '.') count++;
        else if (hit || line[column] === '.') throw Error('Invalid picking at ' + column + ',' + row);
      }
    }
    expect(count).toBe(cells);
  });

  it('covers three world units in one second from the new entrance', () => {
    const start = pointForHallSpatialCell({column: room.entry[0]!, row: room.entry[1]!}, room);
    expect(start.z).toBeGreaterThan(10);
    const party = createHallSpatialParty(start);
    party.move([start, { x: start.x, z: 0 }]);
    expect(party.frame(1, true)[0]!.z).toBeCloseTo(start.z - 3);
  });

  it('keeps inhabitants on the expanded side aisles', () => {
    for (const side of [-1, 1]) {
      const route = routeFor([], side, palier, scale)!;
      expect(Math.abs(route.x)).toBeGreaterThan(10);
      for (let z = route.start; z <= route.end; z += .1)
        expect(targetHallSpatialCell({x: route.x, z}, room)).not.toBeNull();
    }
  });
});
