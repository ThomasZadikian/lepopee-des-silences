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

it('uses distinct cached tones for hostile and allied targeting without changing the shared skin', () => {
  const tones = createFigureTone();
  const geometry = new BoxGeometry();
  const original = new MeshStandardMaterial({ color: '#808080' });
  const a = new Mesh(geometry, original);
  const other = new Mesh(geometry, original);
  const setTone = tones.register(a);
  setTone(false, 'enemy');
  const red = a.material;
  expect(red.color.r).toBeGreaterThan(red.color.g);
  expect(other.material).toBe(original);
  setTone(false, 'ally');
  const green = a.material;
  expect(green.color.g).toBeGreaterThan(green.color.r);
  const dispose = vi.spyOn(green, 'dispose');
  setTone(false, 'enemy');
  expect(a.material).toBe(red);
  setTone(true, 'ally');
  expect(a.material.color.g).toBe(a.material.color.r);
  setTone(false);
  expect(a.material).toBe(original);
  tones.dispose();
  expect(dispose).toHaveBeenCalledOnce();
  original.dispose();
  geometry.dispose();
});
