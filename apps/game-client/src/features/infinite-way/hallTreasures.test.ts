import { describe, expect, it } from 'vitest';
import { hallFloorLayout, projectHallFloor } from './hallFloorLayout';
import { placeHallTreasures } from './hallTreasures';

function node(id: string, row: number, lane: number, type = 'Combat') {
  return { id, row, lane, type, parentNodeIds: [] };
}

describe('Hall floor treasures', () => {
  it('offsets a whole row without squeezing adjacent anchors together', () => {
    const floor = hallFloorLayout([node('a',1,0), node('b',1,1), node('c',1,2), node('d',1,3), node('e',1,4), node('out',2,1,'Exit')]);
    const gems = placeHallTreasures(floor,['b','c','d','out','absent'].map(nodeId => ({ nodeId, canClaim: false })));
    expect(gems.map(gem => gem.nodeId)).toEqual(['b','c','d']);
    const width = 490, height = 425;
    let previous: number | undefined;
    for (const gem of gems) {
      const nodePoint = floor.find(point => point.id === gem.nodeId)!;
      expect(gem.z).toBeLessThan(nodePoint.z); // farther from the camera than the associated foe
      const screen = projectHallFloor(gem, width / height);
      const screenX = screen.x * width / 100;
      if (previous !== undefined) expect(screenX - previous).toBeGreaterThan(30);
      previous = screenX;
    }
  });
});
