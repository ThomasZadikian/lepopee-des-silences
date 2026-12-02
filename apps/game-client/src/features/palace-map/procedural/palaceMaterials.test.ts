import { describe, expect, it } from 'vitest';
import { ROOM_KEYS, THEME_NAMES } from '../composables/tilecraft';
import { generatedSurface, paletteFor, groundRecipe, type SurfaceMaterial } from './palaceMaterials';

describe('Palace materials', () => {
  it('resolves all catalogue rooms and generic themes without losing their original colour identity', () => {
    const palettes = [...ROOM_KEYS, ...THEME_NAMES].map(theme => paletteFor(theme));
    expect(new Set(palettes.map(p => p.material)).size).toBeGreaterThan(7);
    expect(new Set(palettes.map(p => p.top)).size).toBeGreaterThan(20);
    expect(paletteFor('unknown')).toEqual(paletteFor('Threshold'));
  });

  it('keeps the approved hospital and annotated gameplay surfaces distinct from ordinary new flooring', () => {
    const floor = { kind: 'floor', tint: 'frost', theme: 'room.halldentree', elevation: 3 } as const;
    expect(groundRecipe(floor)).toMatchObject({ lift: 3, variant: 0 });
    expect(groundRecipe({ ...floor, surfaceSeed: 8, elevation: -1, cliffLeft: true }))
      .toMatchObject({ lift: 0, variant: 3, cliffLeft: true });
    expect(groundRecipe({ ...floor, theme: 'room.hopital' })).toBeNull();
    expect(groundRecipe({ ...floor, surface: 'carpet' })).toMatchObject({ surface: 'carpet' });
    expect(paletteFor(floor.theme, 'carpet').top).toBe('#8e2f36');
    for (const flags of [{ resolved: true }, { glow: true }, { danger: 'tracks' }, { hidden: 'hint' }, { surface: 'unknown-material' }] as const) {
      expect(groundRecipe({ ...floor, ...flags })).toBeNull();
    }
  });

  it('makes distinct deterministic material patterns, with fully opaque texels', () => {
    const kinds: SurfaceMaterial[] = ['plank', 'parchment', 'moss', 'fracture', 'ripple', 'marble', 'pulse',
      'carpet', 'flagstone', 'clinic', 'crystal'];
    const bytes = kinds.map(k => generatedSurface(k, 2));
    expect(new Set(bytes.map(b => b.join(','))).size).toBe(kinds.length);
    expect(generatedSurface('plank', 2)).toEqual(bytes[0]);
    expect(generatedSurface('plank', 3)).not.toEqual(bytes[0]);
    expect(bytes.every(b => b.every((v, i) => i % 4 !== 3 || v === 255))).toBe(true);
  });
});
