import { Mesh, MeshBasicMaterial } from 'three';
import { describe, expect, it } from 'vitest';
import { allyFloorRankCenters, projectRankLanes } from './formation';
import { createSentinelFloorCracks, pendingSealPulse } from './sentinelFloorCrack';
import { allyFloorSpan, sentinelFloorCrack, sentinelFloorHeight } from './sentinelFloorPaths';

describe('la fissure d’attente au niveau du sol', () => {
  it('ne produit un tracé que sur les rangs alliés et le garde dans la perspective du rang', () => {
    const lanes = projectRankLanes(16 / 9);
    expect(lanes.filter(lane => lane.pendingPath)).toHaveLength(3);
    const front = lanes.find(lane => lane.side === 'ally' && lane.rank === 'front')!;
    const start = /^M([\d.]+) ([\d.]+)/.exec(front.pendingPath ?? '');
    expect(Number(start?.[1])).toBeCloseTo(front.far.x, -1);
    expect(Number(start?.[2])).toBeGreaterThan(front.far.y);
    expect(Number(start?.[2])).toBeLessThan(front.near.y);
    expect(front.pendingPath).not.toBe(projectRankLanes(4 / 3).find(lane => lane.side === 'ally')!.pendingPath);
    expect(sentinelFloorCrack.flat().every(p => p.z > allyFloorSpan.far && p.z < allyFloorSpan.near)).toBe(true);
  });

  it('n’affiche que les rangs armés, sans géométrie verticale ni vibration de position', () => {
    const seals = createSentinelFloorCracks(allyFloorRankCenters);
    expect(seals.group.visible).toBe(false);
    seals.setRanks(new Set(['front', 'back']));
    expect(seals.group.children.filter(child => child.visible).map(child => child.name)).toEqual(['front', 'back']);
    const front = seals.group.getObjectByName('front')!;
    const core = front.children.at(-1) as Mesh;
    const alpha = core.material as MeshBasicMaterial;
    const y = core.geometry.getAttribute('position').getY(0);
    expect(y).toBeCloseTo(sentinelFloorHeight, 2);
    expect(alpha.depthWrite).toBe(false);
    seals.pulse(0, true);
    const low = alpha.opacity;
    seals.pulse(1275, true);
    expect(alpha.opacity).toBeGreaterThan(low);
    expect(core.position.toArray()).toEqual([0, 0, 0]);
    seals.setRanks(new Set());
    expect(seals.group.visible).toBe(false);
    expect(pendingSealPulse(0, false)).toBe(pendingSealPulse(1275, false));
    seals.dispose();
    expect(seals.group.children).toHaveLength(0);
  });
});
