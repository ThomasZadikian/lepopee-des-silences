import { Box3, BufferGeometry, Group, Mesh } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { createPorteurVolume } from './porteurVolume';

describe('le Porteur sculpté', () => {
  it('is a volumetric, grounded model within the old battle anchors', () => {
    const study = createPorteurVolume();
    try {
      const box = new Box3().setFromObject(study.root);
      expect(box.min.y).toBeGreaterThan(-.035);
      expect(box.max.y).toBeLessThan(2.27);
      expect(box.max.y).toBeGreaterThan(2.13);
      expect(box.max.z - box.min.z).toBeGreaterThan(.56);
      for (const key of ['cloth','gesture','front','rear']) {
        const joint = study.root.getObjectByName(`pose-${key}`);
        expect(joint).toBeInstanceOf(Group);
        expect(joint?.children[0]?.children.length).toBeGreaterThan(1);
      }
    } finally { study.dispose(); }
  });

  it('fits the reference study in the same combat box without baking the pose into the rig', () => {
    const study = createPorteurVolume(true);
    try {
      const box = new Box3().setFromObject(study.root);
      expect(box.min.y).toBeGreaterThan(-.035);
      expect(box.max.y).toBeLessThan(2.27);
      expect(box.max.y).toBeGreaterThan(2.10);
      expect(box.max.x - box.min.x).toBeLessThan(1.60);
      expect(study.root.getObjectByName('pose-gesture')?.position.x).toBeGreaterThan(0);
    } finally { study.dispose(); }
  });

  it('releases its generated geometry and materials when rebuilt', () => {
    const study = createPorteurVolume();
    const meshes: Mesh[] = [];
    study.root.traverse(node => { if (node instanceof Mesh) meshes.push(node); });
    expect(meshes.every(item => item.geometry instanceof BufferGeometry)).toBe(true);
    expect(meshes.length).toBeLessThan(44);
    const geometry = vi.spyOn(meshes[0]!.geometry, 'dispose');
    const material = Array.isArray(meshes[0]!.material) ? meshes[0]!.material[0]! : meshes[0]!.material;
    const paint = vi.spyOn(material, 'dispose');
    study.dispose();
    expect(geometry).toHaveBeenCalledOnce();
    expect(paint).toHaveBeenCalledOnce();
  });
});
