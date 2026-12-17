import { describe, expect, it } from 'vitest';
import { Mesh, type MeshBasicMaterial } from 'three';
import { createRankGroundArt, type RankGuidesState } from './rankGroundArt';
import { rankFadeInMs, rankFadeOutMs } from './rankBoard';

const ready: RankGuidesState = { visible:true, motion:true, active:{side:'ally',rank:'back'},
  legal:['front'], hover:'front', sealed:new Set(['middle']), safe:new Set() };

describe('repères tactiques du sol 3D', () => {
  it('fades out once, can reverse mid-fade, then honors reduced motion immediately', () => {
    const art = createRankGroundArt();
    try {
      const fills = art.group.children.filter(child => child instanceof Mesh) as Mesh<never,MeshBasicMaterial>[];
      expect(fills).toHaveLength(6);
      art.set(ready,0);
      expect(art.group.visible).toBe(false);
      art.update(rankFadeInMs);
      expect(fills[0]!.material.opacity).toBeCloseTo(.113);
      expect(fills[2]!.material.opacity).toBeCloseTo(.22);
      art.set({...ready,visible:false},300);
      art.update(300+rankFadeOutMs/2);
      const half = fills[0]!.material.opacity;
      expect(half).toBeCloseTo(.113/2);
      art.set({...ready,visible:true},390);
      expect(fills[0]!.material.opacity).toBeCloseTo(half);
      art.update(390+rankFadeInMs);
      expect(fills[0]!.material.opacity).toBeCloseTo(.113);
      art.set({...ready,visible:false,motion:false},700);
      expect(art.group.visible).toBe(false);
      expect(art.moving(700)).toBe(false);
    } finally { art.dispose(); }
  });
});
