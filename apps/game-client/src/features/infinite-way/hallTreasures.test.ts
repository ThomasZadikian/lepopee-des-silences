import { DepthTexture, Mesh, ShaderMaterial, type WebGLRenderer } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { hallFloorLayout, projectHallFloor } from './hallFloorLayout';
import { createHallTreasureArt } from './hallTreasureArt';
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

  it('uses the room depth, follows motion preference, and removes only the collected glint', () => {
    const depth = new DepthTexture(840, 620);
    const art = createHallTreasureArt(depth);
    const a = { nodeId: 'chosen', canClaim: true, x: .86, z: -2 };
    const b = { nodeId: 'later', canClaim: false, x: 2, z: -4 };
    art.update([a,b]);
    expect(art.hasGlints).toBe(true);
    const locked = art.scene.getObjectByName('Éclats · later') as Mesh;
    const ready = art.scene.getObjectByName('Éclats · chosen') as Mesh;
    const mat = ready.material as ShaderMaterial;
    expect(ready.position.z).toBe(a.z);
    expect(mat.uniforms.hallDepth?.value).toBe(depth);
    expect(mat.uniforms.claimable?.value).toBe(1);
    expect(mat.fragmentShader).toContain('if (gl_FragCoord.z > wallDepth');
    const renderer = { getDrawingBufferSize: vi.fn(target => target.set(840,620)) } as unknown as WebGLRenderer;
    art.tick(renderer, 2500, false);
    expect(mat.uniforms.motionEnabled?.value).toBe(0);
    art.tick(renderer, 4600, true);
    expect(mat.uniforms.motionEnabled?.value).toBe(1);
    art.update([b]);
    expect(art.scene.children).toEqual([locked]);
    art.dispose();
    expect(art.hasGlints).toBe(false);
  });
});
