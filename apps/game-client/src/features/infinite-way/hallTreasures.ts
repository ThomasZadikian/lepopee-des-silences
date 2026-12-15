import type { HallFloorPoint } from './hallFloorLayout';

export type HallTreasurePlacement = {
  nodeId: string;
  canClaim: boolean;
  x: number;
  z: number;
};

export function placeHallTreasures(
  floor: readonly HallFloorPoint[],
  sites: readonly Pick<HallTreasurePlacement, 'nodeId' | 'canClaim'>[],
): HallTreasurePlacement[] {
  const anchors = new Map(floor.map(point => [point.id, point]));
  return sites.flatMap(site => {
    const node = anchors.get(site.nodeId);
    if (!node || node.exit) return [];
    // A row shares an offset direction. Two neighbors can never converge on
    // the same glint (as happened when both drifted toward the middle).
    const direction = node.row % 2 === 0 ? -1 : 1;
    return [{ ...site, x: node.x + direction * .86, z: node.z - .94 }];
  });
}
