import { describe, expect, it } from 'vitest';
import { Box3, Mesh, MeshStandardMaterial } from 'three';
import { ROOM_KEYS, THEME_NAMES, obstacleVariantCount } from '../composables/tilecraft';
import { groundRecipe, obstacleRecipe } from './palaceMaterials';
import { makePalaceGround } from './palaceGround';
import { SCULPTED_PROPS, propRecipe } from './palaceProps';

describe('scene geometry', () => {
  it('models furniture with a tall footprint and leaves tactical symbols to the established artwork', () => {
    const geometry = makePalaceGround();
    const signatures = new Set();
    for (const prop of SCULPTED_PROPS) {
      const recipe = propRecipe({ kind: 'prop', theme: 'room.halldentree', prop });
      expect(recipe).not.toBeNull();
      const mesh = geometry.build(recipe!);
      const bounds = new Box3().setFromObject(mesh);
      expect(mesh.children.length).toBeGreaterThanOrEqual(2);
      expect(bounds.min.y).toBeGreaterThan(-.035);
      expect(bounds.max.y).toBeLessThan(1.25);
      signatures.add(bounds.max.y.toFixed(2));
    }
    expect(signatures.size).toBeGreaterThanOrEqual(10);
    expect(propRecipe({ kind: 'prop', prop: 'star' })).toBeNull();
    expect(propRecipe({ kind: 'prop', theme: 'room.hopital', prop: 'bench' })).toBeNull();
    expect(obstacleRecipe({ kind: 'obstacle', theme: 'room.hopital', variant: 0 })).toBeNull();
    geometry.dispose();
  });

  it('covers all obstacle profiles and keeps raised stands on the same anchors as flat ground', () => {
    const geometry = makePalaceGround();
    const signatures = new Map<string, number>();
    for (const theme of [...ROOM_KEYS, ...THEME_NAMES]) {
      if (theme === 'room.hopital') continue;
      const base = { kind: 'floor', theme, tint: 'frost', elevation: 0 } as const;
      const flat = groundRecipe(base)!;
      const raised = groundRecipe({ ...base, elevation: 3, cliffFarLeft: true, cliffFarRight: true })!;
      const ground = geometry.build(flat);
      const upper = geometry.build(raised);
      const minMax = (group: ReturnType<typeof geometry.build>) => new Box3().setFromObject(group);
      expect(minMax(upper).max.y - minMax(ground).max.y).toBeCloseTo(0.7655, 3);
      expect(upper.children.length).toBeGreaterThan(ground.children.length);
      expect(geometry.build({ ...flat, cliffLeft: true, cliffRight: true }).children.length).toBeGreaterThan(ground.children.length);
      const surface = (ground.children[1] as Mesh).material as MeshStandardMaterial;
      expect(surface.map?.image.data?.byteLength).toBe(64 * 64 * 4);
      if (theme === 'room.halldentree') {
        const carpet = geometry.build(groundRecipe({ ...base, surface: 'carpet' })!);
        expect(carpet.children.length).toBeGreaterThan(ground.children.length);
        expect(((carpet.children[1] as Mesh).material as MeshStandardMaterial).color.getHex())
          .not.toBe(surface.color.getHex());
      }
      for (let variant = 0; variant < obstacleVariantCount(theme); variant++) {
        const recipe = obstacleRecipe({ kind: 'obstacle', theme, variant, elevation: 0 })!;
        const wall = geometry.build(recipe);
        const box = minMax(wall);
        expect(box.max.y).toBeGreaterThan(.12);
        expect(box.min.x).toBeGreaterThanOrEqual(-.51);
        expect(box.max.z).toBeLessThanOrEqual(.51);
        const known = signatures.get(recipe.obstacle);
        if (known !== undefined) expect(box.max.y).toBeCloseTo(known);
        signatures.set(recipe.obstacle, box.max.y);
      }
    }
    expect(signatures.size).toBeGreaterThanOrEqual(13);
    geometry.dispose();
  });
});
