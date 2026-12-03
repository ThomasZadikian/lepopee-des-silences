import { afterEach, describe, expect, it, vi } from 'vitest';

import { playSort, SORTS } from '../../palace-map/composables/sorts';
import { fallbackSortId, sortIdForSkillKey, useSortEffects } from './useSortEffects';

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

const MAPPED_SKILLS = [
  'canon.skill.fondations-de-thomas',
  'canon.skill.rempart',
  'canon.skill.dictee',
  'canon.skill.impulsivite',
  'canon.skill.frappe-denclume',
  'canon.skill.larme-elise',
  'canon.skill.berceuse-inversee',
  'canon.skill.silence-partage',
  'canon.skill.se-taire',
  'canon.skill.flamme-froide',
  'canon.skill.regard-infantile',
  'canon.skill.injection-blanche',
  'canon.skill.curee',
  'canon.skill.vol-a-la-tire',
] as const;

describe('tactical spell effects', () => {
  it('resolves only when the painted effect has completed', async () => {
    vi.useFakeTimers();
    const effects = useSortEffects();
    let completed = false;

    const running = effects.launchSort(
      'fondations',
      0,
      0,
      { width: 1, height: 1, elevation: [0], floor: [true] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
    ).then(() => { completed = true; });

    expect(effects.activeSorts.value).toHaveLength(1);
    expect(completed).toBe(false);

    await vi.runAllTimersAsync();
    await running;

    expect(completed).toBe(true);
    expect(effects.activeSorts.value).toHaveLength(0);
  });

  it('converts the catalog OKLCH colour to RGB once, before the paint loop', async () => {
    const pixel = vi.fn().mockReturnValueOnce({ data: new Uint8ClampedArray([254, 145, 105, 255]) });
    const ctx = { fillStyle: '', fillRect: vi.fn(), clearRect: vi.fn(), getImageData: pixel };
    const getContext = vi.fn().mockReturnValue(ctx);
    const canvas = { width: 0, height: 0, getContext };
    vi.stubGlobal('document', { createElement: vi.fn().mockReturnValue(canvas) });

    const effects = useSortEffects();
    const running = effects.launchSort(
      'generique-physique-single', 0, 0, { width: 1, height: 1, elevation: [0] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
      0, 0, 'Single', 'oklch(0.81 0.16 38)',
    );

    expect(effects.activeSorts.value[0]?.color).toBe('#fe9169');
    expect(getContext).toHaveBeenCalledWith('2d', { willReadFrequently: true });
    expect(pixel).toHaveBeenCalledExactlyOnceWith(0, 0, 1, 1);
    effects.reset();
    await running;
  });

  it('keeps the spell palette if a catalog colour cannot be painted', async () => {
    const make = vi.fn().mockReturnValue({
      getContext: () => ({ fillStyle: '', fillRect: vi.fn(), clearRect: vi.fn(), getImageData: () => ({ data: new Uint8ClampedArray(4) }) }),
    });
    vi.stubGlobal('document', { createElement: make });
    const effects = useSortEffects();
    const running = effects.launchSort(
      'generique-physique-single', 0, 0, { width: 1, height: 1, elevation: [0] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
      0, 0, 'Single', 'not-a-colour',
    );
    expect(effects.activeSorts.value[0]?.color).toBe('#c8394a');
    effects.reset();
    await running;
  });

  it('falls back to the spell palette if a 2D context is unavailable', async () => {
    vi.stubGlobal('document', { createElement: () => ({ getContext: () => null }) });
    const effects = useSortEffects();
    const running = effects.launchSort(
      'generique-physique-single', 0, 0, { width: 1, height: 1, elevation: [0] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
      0, 0, 'Single', 'oklch(0.81 0.16 38)',
    );
    expect(effects.activeSorts.value[0]?.color).toBe('#c8394a');
    effects.reset();
    await running;
  });

  it('preserves hexadecimal RGB without allocating a colour canvas', async () => {
    const createElement = vi.fn();
    vi.stubGlobal('document', { createElement });
    const effects = useSortEffects();
    const running = effects.launchSort(
      'generique-physique-single', 0, 0, { width: 1, height: 1, elevation: [0] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
      0, 0, 'Single', '#A1b2c3',
    );
    expect(effects.activeSorts.value[0]?.color).toBe('#A1b2c3');
    expect(createElement).not.toHaveBeenCalled();
    effects.reset();
    await running;
  });

  it('restores both Canvas state scopes if the ground glow fails mid-paint', () => {
    const error = new Error('test gradient');
    const ctx = {
      save: vi.fn(), restore: vi.fn(), translate: vi.fn(), scale: vi.fn(),
      createRadialGradient: () => ({ addColorStop: () => { throw error; } }),
    };
    expect(() => playSort(
      ctx, 'generique-physique-single', [{ cx: 300, cy: 200, ux: 36, uy: 18, center: true }],
      0.4,
    )).toThrow(error);
    expect(ctx.restore).toHaveBeenCalledTimes(2);
    expect(ctx.save).toHaveBeenCalledTimes(2);
  });

  it('resolves a running effect when the scene is reset', async () => {
    vi.useFakeTimers();
    const effects = useSortEffects();
    const running = effects.launchSort(
      'fondations',
      0,
      0,
      { width: 1, height: 1, elevation: [0], floor: [true] },
      { canvasWidth: 800, canvasHeight: 600, gridWidth: 1, gridHeight: 1 },
    );

    effects.reset();
    await running;

    expect(effects.activeSorts.value).toHaveLength(0);
  });

  it.each(MAPPED_SKILLS)('maps %s to an existing painted effect', (skillKey) => {
    const sortId = sortIdForSkillKey(skillKey);

    expect(sortId).not.toBeNull();
    expect(SORTS).toHaveProperty(sortId!);
  });

  it('does not invent an effect for an unpainted skill', () => {
    expect(sortIdForSkillKey('canon.skill.inconnue')).toBeNull();
  });
});

describe('fallbackSortId — repli générique pour les sorts non peints', () => {
  const shapes = ['Single', 'Cross', 'Diamond', 'Map'] as const;
  const categories = [
    { category: 'Magic', flavor: 'magique' },
    { category: 'Physical', flavor: 'physique' },
    { category: undefined, flavor: 'physique' },
  ] as const;

  it.each(shapes.flatMap((shape) => categories.map((c) => [shape, c] as const)))(
    'maps shape=%s category=%s to a painted generic entry',
    (shape, { category, flavor }) => {
      const sortId = fallbackSortId(category, shape);

      expect(sortId).toBe(`generique-${flavor}-${shape.toLowerCase()}`);
      expect(SORTS).toHaveProperty(sortId);
    },
  );

  it('defaults to a physical single-target repli when the shape is missing', () => {
    const sortId = fallbackSortId(undefined, undefined);

    expect(sortId).toBe('generique-physique-single');
    expect(SORTS).toHaveProperty(sortId);
  });

  it('is case-insensitive on the tactical area shape', () => {
    expect(fallbackSortId('Magic', 'DIAMOND')).toBe('generique-magique-diamond');
  });
});
