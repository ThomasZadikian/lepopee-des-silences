import { describe, expect, it } from 'vitest';
import { Box3, Group, Mesh, MeshStandardMaterial } from 'three';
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
    expect(hospitalRecipe({ kind: 'actor', theme: 'room.halldentree', elevation: 1, figureId: 'porteur', variant: 2 }))
      .toEqual({ kind: 'actor', figureId: 'porteur', variant: 2 });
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
    expect(floor.children.at(-1)?.children[0]?.rotation.y).toBe(Math.PI / 2);
    expect(a.build({ kind: 'floor', variant: 0, farLeft: false, farRight: true }).children.at(-1)?.children[0]?.rotation.y)
      .toBe(0);
    const getPixels = (group: Group) => {
      const firstPart = group.children[0] as Mesh;
      return (firstPart.material as MeshStandardMaterial).map?.image.data;
    };
    const quiet = a.build({ kind: 'floor', variant: 1, farLeft: false, farRight: false, quiet: true });
    expect(((quiet.children[1] as Mesh).material as MeshStandardMaterial).map?.image.data).not.toEqual(getPixels(bed));
    const replica = b.build({ kind: 'prop', prop: 'cot' });
    expect(getPixels(bed)).toEqual(getPixels(replica));
    const materials = bed.children.filter((part): part is Mesh => part instanceof Mesh)
      .map((part) => part.material as MeshStandardMaterial);
    expect(new Set(materials.map((m) => m.map)).size).toBeGreaterThan(3);
    expect(getPixels(floor)).not.toEqual(getPixels(bed));
    const fabric = bed.children.find((part) => part instanceof Mesh && part.geometry.type === 'PlaneGeometry')!;
    const mattress = bed.children.find((part) => part.position.y === .286)!;
    expect(new Box3().setFromObject(fabric).min.y).toBeGreaterThan(new Box3().setFromObject(mattress).max.y);
    for (const prop of ['medicineCabinet', 'IVStand', 'surgicalTray', 'bandageRoll', 'driedFlowers', 'windowDrape', 'nightstandCandle'] as const) {
      expect(a.build({ kind: 'prop', prop }).children.length).toBeGreaterThan(2);
    }
    a.dispose();
    b.dispose();
  });
});

it('raises a solid floor and its fixtures by the same tactical elevation', () => {
  const kit = makeHospitalKit();
  const base = { kind: 'floor', variant: 1, farLeft: false, farRight: false } as const;
  const flat = new Box3().setFromObject(kit.build({ ...base, battleElevation: 0 }));
  const raised = new Box3().setFromObject(kit.build({ ...base, battleElevation: 3 }));
  expect(raised.max.y - flat.max.y).toBeCloseTo(60 / ((128 / Math.SQRT2) * Math.cos(Math.PI / 6)));
  expect(raised.min.y).toBeCloseTo(flat.min.y);
  const props = [0, 1, 2].map(variant => kit.build({ kind: 'obstacle', variant, elevation: 2, lamp: false }));
  expect(new Set(props.map(prop => new Box3().setFromObject(prop).max.y)).size).toBe(3);
  const lamp = kit.build({ kind: 'obstacle', variant: 1, elevation: 2, lamp: true });
  const emitter = lamp.children.at(-1)?.children.find(part => part instanceof Mesh
    && (part.material as MeshStandardMaterial).emissive.getHex() !== 0);
  expect(emitter).toBeDefined();
  expect(hospitalRecipe({ kind: 'obstacle', theme: 'room.hopital', variant: 2, elevation: 1 })).toBeNull();
  expect(hospitalRecipe({ kind: 'obstacle', theme: 'room.hopital', variant: -1, elevation: 9, battle: true, lamp: true }))
    .toEqual({ kind: 'obstacle', variant: 2, elevation: 3, lamp: true });
  kit.dispose();
});
