import { describe, expect, it, vi } from 'vitest';
import { amberPorteur, amberPorteurRig, useAmberPorteur } from './porteurStudy';
import { asSvgPath, profileDesigns } from './figureProfiles';
import { Box3 } from 'three';

describe('étude Ambre du Porteur', () => {
  it('is opt-in only in Vite development', () => {
    expect(useAmberPorteur(false, 'ambre')).toBe(false);
    expect(useAmberPorteur(true, undefined)).toBe(false);
    expect(useAmberPorteur(true, 'AMBRe')).toBe(false);
    expect(useAmberPorteur(true, 'ambre')).toBe(true);
    expect(useAmberPorteur(true, 'ambre-reference')).toBe(true);
    expect(useAmberPorteur(false, 'ambre-reference')).toBe(false);
  });

  it('fits the existing combat frame and keeps all lantern pieces on the animated hand', () => {
    const [left, top, width, height] = profileDesigns.porteur!.viewBox;
    const names = amberPorteur.map(piece => piece.name);
    expect(new Set(names).size).toBe(names.length);
    for (const piece of amberPorteur) {
      expect(asSvgPath(piece)).toMatch(/^M.*Z$/);
      for (const [x, y] of piece.outline) {
        expect(x).toBeGreaterThanOrEqual(left);
        expect(x).toBeLessThanOrEqual(left + width);
        expect(-y).toBeGreaterThanOrEqual(top);
        expect(-y).toBeLessThanOrEqual(top + height);
      }
    }
    const parts = Object.values(amberPorteurRig).flatMap(joint => joint.parts);
    expect(new Set(parts).size).toBe(parts.length);
    expect(parts).toEqual(expect.arrayContaining(amberPorteur.filter(piece => piece.joint).map(piece => piece.name)));
    expect(amberPorteurRig.gesture.parts).toEqual(
      expect.arrayContaining(names.filter(name => name.startsWith('lanterne'))),
    );
  });

  it('builds a finite, ground-aligned Three.js relief and all four joints', async () => {
    vi.stubEnv('VITE_PORTEUR_STUDY', 'ambre');
    vi.resetModules();
    const { makeConstellationArt } = await import('./constellationArt');
    const art = makeConstellationArt();
    try {
      const model = art.figure('porteur');
      const bounds = new Box3().setFromObject(model);
      expect(bounds.min.y).toBeGreaterThan(-.06);
      expect(bounds.max.y).toBeLessThan(2.27);
      for (const joint of Object.keys(amberPorteurRig))
        expect(model.getObjectByName(`pose-${joint}`)?.children.length).toBeGreaterThan(0);
    } finally {
      art.dispose();
      vi.unstubAllEnvs();
      vi.resetModules();
    }
  });
});
