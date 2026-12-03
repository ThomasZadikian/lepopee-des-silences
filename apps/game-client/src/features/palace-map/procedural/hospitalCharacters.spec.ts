import { Box3, Mesh, MeshStandardMaterial, type Group } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { makeHospitalCharacters } from './hospitalCharacters';

const signatures = [
  ['porteur', 'besace', 'lantern-light'],
  ['elise', 'straight-robe', 'closed-mouth'],
  ['thomas', 'square-shoulder', 'logbook'],
  ['mane', 'open-palm', 'trailing-scarf'],
  ['mina', 'washed-out-dress', 'plush'],
  ['john', 'low-step', 'ruin-relic'],
  ['infirmiere-deni', 'eyeless-cap', 'trolley'],
  ['souvenir-alite', 'hospital-bed', 'empty-shroud'],
  ['regisseur-blanc', 'long-white-coat', 'long-keyring'],
  ['veilleur-tapis', 'sewn-carpet', 'faceless-head'],
] as const;

function meshes(figure: Group) {
  const values: Mesh[] = [];
  figure.traverse((object) => { if (object instanceof Mesh) values.push(object); });
  return values;
}

describe('procedural hospital character kit', () => {
  it.each(signatures)('%s keeps its canon details and stays within the sprite frame', (id, first, second) => {
    const kit = makeHospitalCharacters();
    try {
      const figure = kit.build(id)!;
      expect(figure.getObjectByName(first)).toBeDefined();
      expect(figure.getObjectByName(second)).toBeDefined();
      const bounds = new Box3().setFromObject(figure);
      expect(bounds.min.y).toBeCloseTo(0, 3);
      expect(bounds.max.y).toBeGreaterThan(0.65);
      expect(bounds.max.y).toBeLessThan(2.15);
      expect(bounds.max.x - bounds.min.x).toBeLessThan(1.45);
      expect(bounds.max.z - bounds.min.z).toBeLessThan(1.55);
      for (const mesh of meshes(figure)) {
        const mat = mesh.material as MeshStandardMaterial;
        expect(mat.map).toBeNull();
        expect(mat.normalMap).toBeNull();
      }
    } finally { kit.dispose(); }
  });

  it('distinguishes Mina’s height and Thomas’s breadth, with no imitation for unknown IDs', () => {
    const kit = makeHospitalCharacters();
    try {
      const mina = new Box3().setFromObject(kit.build('mina')!);
      const porteur = new Box3().setFromObject(kit.build('porteur')!);
      const thomas = new Box3().setFromObject(kit.build('thomas')!);
      const elise = new Box3().setFromObject(kit.build('elise')!);
      expect(mina.max.y).toBeLessThan(porteur.max.y * 0.78);
      expect(thomas.max.x - thomas.min.x).toBeGreaterThan(elise.max.x - elise.min.x + 0.12);
      expect(kit.build('unknown-figure')).toBeNull();
    } finally { kit.dispose(); }
  });

  it('shares primitives between independent builds and releases the kit only once', () => {
    const kit = makeHospitalCharacters();
    const first = kit.build('porteur')!;
    const second = kit.build('porteur')!;
    expect(first).not.toBe(second);
    expect(meshes(first)[0].geometry).toBe(meshes(second)[0].geometry);
    expect(meshes(first)[0].material).toBe(meshes(second)[0].material);
    const geometryDispose = vi.spyOn(meshes(first)[0].geometry, 'dispose');
    const materialDispose = vi.spyOn(meshes(first)[0].material as MeshStandardMaterial, 'dispose');
    kit.dispose();
    kit.dispose();
    expect(geometryDispose).toHaveBeenCalledTimes(1);
    expect(materialDispose).toHaveBeenCalledTimes(1);
    expect(kit.build('porteur')).toBeNull();
  });
});
