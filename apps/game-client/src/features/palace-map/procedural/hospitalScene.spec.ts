import { describe, expect, it } from 'vitest';
import { Group, Mesh, MeshStandardMaterial } from 'three';
import { hospitalRecipe, makeHospitalKit } from './hospitalScene';

describe('procedural hospital', () => {
  const tile = { kind: 'floor', theme: 'room.hopital', tint: 'neutral', elevation: 2 } as const;

  it('only replaces ordinary floor and decorative furniture in the hospital', () => {
    expect(hospitalRecipe({ ...tile, surfaceSeed: 3, cliffFarRight: true })).toEqual({
      kind: 'floor', variant: 3, farLeft: false, farRight: true,
    });
    expect(hospitalRecipe({ ...tile, theme: 'room.halldentree' })).toBeNull();
    expect(hospitalRecipe({ ...tile, danger: 'tracks' })).toBeNull();
    expect(hospitalRecipe({ ...tile, hidden: 'hint' })).toBeNull();
    expect(hospitalRecipe({ ...tile, surface: 'carpet' })).toBeNull();
    expect(hospitalRecipe({ kind: 'prop', theme: 'room.hopital', prop: 'threshold' })).toBeNull();
    expect(hospitalRecipe({ ...tile, quiet: true, wardWindow: 'right', cliffFarRight: true }))
      .toMatchObject({ window: 'right', quiet: true });
    expect(hospitalRecipe({ ...tile, wardWindow: 'left', cliffFarLeft: true }))
      .toMatchObject({ window: 'left' });
    expect(hospitalRecipe({ ...tile, wardWindow: 'left' })).not.toHaveProperty('window');
    expect(hospitalRecipe({ kind: 'actor', theme: 'room.hopital', elevation: 0, figureId: 'porteur', variant: 4 }))
      .toEqual({ kind: 'actor', figureId: 'porteur', variant: 1 });
    expect(hospitalRecipe({ kind: 'actor', theme: 'room.hopital', elevation: 0, figureId: 'unknown', variant: 0 }))
      .toBeNull();
  });

  it('assembles reusable generated geometry and a repeatable palette', () => {
    const a = makeHospitalKit();
    const b = makeHospitalKit();
    const bed = a.build({ kind: 'prop', prop: 'cot' });
    expect(bed).toBeInstanceOf(Group);
    expect(bed.children.length).toBeGreaterThan(8);
    expect(bed.children.every((part) => part instanceof Mesh)).toBe(true);
    const floor = a.build({ kind: 'floor', variant: 2, farLeft: true, farRight: false, window: 'left' });
    expect(floor.children.length).toBeGreaterThan(2);
    expect(floor.children.at(-1)?.rotation.y).toBe(Math.PI / 2);
    expect(a.build({ kind: 'floor', variant: 0, farLeft: false, farRight: true }).children.at(-1)?.rotation.y)
      .toBe(0);
    const getPixels = (group: Group) => {
      const firstPart = group.children[0] as Mesh;
      return (firstPart.material as MeshStandardMaterial).map?.image.data;
    };
    const quiet = a.build({ kind: 'floor', variant: 1, farLeft: false, farRight: false, quiet: true });
    expect(((quiet.children[1] as Mesh).material as MeshStandardMaterial).map?.image.data).not.toEqual(getPixels(bed));
    expect(getPixels(bed)).toEqual(getPixels(b.build({ kind: 'floor', variant: 2, farLeft: false, farRight: true })));
    for (const prop of ['medicineCabinet', 'IVStand', 'surgicalTray', 'bandageRoll', 'driedFlowers', 'windowDrape', 'nightstandCandle'] as const) {
      expect(a.build({ kind: 'prop', prop }).children.length).toBeGreaterThan(2);
    }
    a.dispose();
    b.dispose();
  });
});
