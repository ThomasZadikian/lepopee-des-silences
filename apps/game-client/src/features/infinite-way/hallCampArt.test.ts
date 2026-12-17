import { DepthTexture, Group, type Mesh, type ShaderMaterial, type Vector2, type WebGLRenderer } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createHallCampArt } from './hallCampArt';
import { HALL_FLOOR_Y } from './hallFloorLayout';

describe('Hall camp artwork', () => {
  it('places every rest on the real floor even when absent from the current choices', () => {
    const hall = new Group();
    const depth = new DepthTexture(840,620);
    const art = createHallCampArt(hall, [
      { id: 'enemy', row: 1, x: -1, z: -1, exit: false, parents: [] },
      { id: 'rest', row: 2, x: 2, z: -4, exit: false, parents: [], rest: true },
      { id: 'later', row: 3, x: 3, z: -6, exit: false, parents: [], rest: true },
      { id: 'exit', row: 4, x: 0, z: -8, exit: true, parents: [] },
    ], depth);
    const renderer = { getDrawingBufferSize: vi.fn((size: Vector2) => size.set(840,620)) } as unknown as WebGLRenderer;
    try {
      art.update({ current: 'start', reachable: ['enemy'] });
      expect(art.hasCamps).toBe(true);
      expect(art.scene.children).toHaveLength(2);
      const base = hall.getObjectByName('Pierres du feu · rest')!;
      expect(base.position.toArray()).toEqual([2,HALL_FLOOR_Y,-4]);
      expect(base.children).toHaveLength(11);
      const fire = art.scene.getObjectByName('Flamme du feu · rest') as Mesh;
      const material = fire.material as ShaderMaterial;
      expect(material.uniforms.hallDepth?.value).toBe(depth);
      expect(material.uniforms.intensity?.value).toBe(.82);
      expect(fire.position.y).toBeGreaterThan(base.position.y + .35);
      art.update({ current: 'enemy', reachable: ['rest'] });
      expect(material.uniforms.intensity?.value).toBe(1);
      art.update({ current: 'later', reachable: [], visited: ['rest'] });
      expect(material.uniforms.intensity?.value).toBe(.56);
      art.tick(renderer, 2500, true);
      expect(material.uniforms.motionEnabled?.value).toBe(1);
      art.tick(renderer, 2800, false);
      expect(material.uniforms.motionEnabled?.value).toBe(0);
    } finally { art.dispose(); }
    expect(hall.children).toHaveLength(0);
    expect(art.scene.children).toHaveLength(0);
  });
});
