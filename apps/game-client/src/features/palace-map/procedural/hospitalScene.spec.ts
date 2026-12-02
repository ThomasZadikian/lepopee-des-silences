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
  });

  it('assembles reusable generated geometry and a repeatable palette', () => {
    const a = makeHospitalKit();
    const b = makeHospitalKit();
    const bed = a.build({ kind: 'prop', prop: 'cot' });
    expect(bed).toBeInstanceOf(Group);
    expect(bed.children.length).toBeGreaterThan(8);
    expect(bed.children.every((part) => part instanceof Mesh)).toBe(true);
    const floor = a.build({ kind: 'floor', variant: 2, farLeft: true, farRight: false });
    expect(floor.children.length).toBeGreaterThan(2);
    const getPixels = (group: Group) => {
      const firstPart = group.children[0] as Mesh;
      return (firstPart.material as MeshStandardMaterial).map?.image.data;
    };
    expect(getPixels(bed)).toEqual(getPixels(b.build({ kind: 'floor', variant: 2, farLeft: false, farRight: true })));
    for (const prop of ['medicineCabinet', 'IVStand', 'surgicalTray', 'bandageRoll', 'driedFlowers'] as const) {
      expect(a.build({ kind: 'prop', prop }).children.length).toBeGreaterThan(2);
    }
    a.dispose();
    b.dispose();
  });
});
