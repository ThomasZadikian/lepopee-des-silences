import { describe, expect, it, vi } from 'vitest';
import { BoxGeometry, Group, Mesh, MeshStandardMaterial } from 'three';
import { createFigureTone } from './figureTone';

describe('skins hors de portée', () => {
  it('greys only the registered target and restores its original shared material', () => {
    const tone = createFigureTone();
    const material = new MeshStandardMaterial({ color: '#b18846', emissive: '#ff00ee' });
    const geometry = new BoxGeometry();
    const root = new Group();
    const target = new Mesh(geometry, material);
    const other = new Mesh(geometry, material);
    root.add(target);
    const mute = tone.register(root);
    mute(true);
    const grey = target.material;
    expect(grey).not.toBe(material);
    expect(grey.color.r).toBe(grey.color.g);
    expect(grey.color.g).toBe(grey.color.b);
    expect(grey.emissive.r).toBe(grey.emissive.b);
    expect(other.material).toBe(material);
    const release = vi.spyOn(grey, 'dispose');
    mute(false);
    expect(target.material).toBe(material);
    tone.dispose();
    expect(release).toHaveBeenCalledOnce();
    geometry.dispose(); material.dispose();
  });
});
