import { createCanvas, Path2D, type Canvas } from '@napi-rs/canvas';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import {
  bakeCombatant, combatantInfo, getCombatantSprite, PROPOSITION_IDS, ROSTER_IDS,
} from './bestiaire.js';
import {
  ALLY_ROLES, createTileForge, drawActionPips, drawAmbient, drawBackdrop, drawCombatGrade,
  drawDangerAura, drawDeployFx, drawDissolveFx, drawFireFx, drawFogOfWar, drawImpactFx,
  drawRevealFx, drawStarFx, drawUnitRing, HIGHLIGHT_VARIANTS, obstacleVariantCount,
  PROP_KINDS, PROP_SPRITE_H, SPRITE_H, SPRITE_W, THEME_NAMES, TILE,
} from './tilecraft.js';

const paintedPixels = (canvas: Canvas) => {
  const { data } = canvas.getContext('2d').getImageData(0, 0, canvas.width, canvas.height);
  let count = 0;
  for (let i = 3; i < data.length; i += 4) if (data[i]! > 24) count += 1;
  return count;
};

function expectSprite(canvas: Canvas, height: number) {
  expect([canvas.width, canvas.height]).toEqual([SPRITE_W, height]);
  const count = paintedPixels(canvas);
  expect(count).toBeGreaterThan(30);
  expect(count).toBeLessThan(canvas.width * canvas.height * 0.95);
}

beforeEach(() => {
  // Use the real native 2D rasterizer. Only browser canvas allocation is adapted to Node.
  vi.stubGlobal('Path2D', Path2D);
  vi.stubGlobal('document', { createElement: (tag: string) => {
    if (tag !== 'canvas') throw new Error('Expected canvas allocation');
    return createCanvas(1, 1);
  } });
});

afterEach(() => vi.unstubAllGlobals());

describe('procedural Canvas bestiary', () => {
  it.each([...new Set<string>([...ROSTER_IDS, ...PROPOSITION_IDS])])(
    '%s renders a silhouette without stored art', (id) => {
      const info = combatantInfo(id);
      expect(info?.name).toBeTruthy();
      for (let variant = 0; variant < (info?.variants?.length ?? 1); variant += 1) {
        expectSprite(bakeCombatant(id, variant), PROP_SPRITE_H);
      }
    },
  );

  it('uses deterministic pixels, preserves distinct variants and reuses baked sprites', () => {
    const id = ROSTER_IDS.find((key: string) => combatantInfo(key)?.variants?.length > 1)!;
    const first = getCombatantSprite(id, 0);
    expect(getCombatantSprite(id, 0)).toBe(first);
    expect(bakeCombatant(id, 0).data().equals(first.data())).toBe(true);
    expect(getCombatantSprite(id, 1).data().equals(first.data())).toBe(false);
  });

  it('returns a transparent sprite and no metadata for an unknown catalog ID', () => {
    const id = 'missing-test-character';
    expect(combatantInfo(id)).toBeNull();
    expect(paintedPixels(bakeCombatant(id))).toBe(0);
  });
});

describe('procedural Canvas terrain', () => {
  it.each(THEME_NAMES)('%s renders the floor, all obstacle variants and scenery', (theme) => {
    const forge = createTileForge({ grain: 0.4 });
    expectSprite(forge.getSprite({ kind: 'floor', theme, elevation: 0 }), SPRITE_H);
    expectSprite(forge.getSprite({
      kind: 'floor', theme, elevation: TILE.MAX, cliffLeft: true, cliffRight: true,
      cliffFarLeft: true, cliffFarRight: true, glow: true, resolved: true,
    }), SPRITE_H);
    for (let variant = 0; variant < obstacleVariantCount(theme); variant += 1) {
      expectSprite(forge.getSprite({ kind: 'obstacle', theme, variant, elevation: 2 }), PROP_SPRITE_H);
    }
    const scene = createCanvas(320, 220);
    const ctx = scene.getContext('2d');
    drawBackdrop(ctx, 320, 220, theme, 300, 'seed');
    expect(paintedPixels(scene)).toBe(320 * 220);
    ctx.clearRect(0, 0, 320, 220);
    drawAmbient(ctx, 320, 220, theme, 1300);
    expect(paintedPixels(scene)).toBeGreaterThan(0);
  });

  it.each(PROP_KINDS)('%s decor has a nonempty transparent sprite', (prop) => {
    expectSprite(createTileForge({ grain: 0.4 }).getSprite({ kind: 'prop', theme: 'Threshold', prop }), PROP_SPRITE_H);
  });

  it.each(HIGHLIGHT_VARIANTS)('%s tactical marker remains visible', (variant) => {
    expectSprite(createTileForge().getSprite({ kind: 'highlight', variant, elevation: 2 }), SPRITE_H);
  });

  it.each(ALLY_ROLES)('%s generic combat figure renders', (role) => {
    expectSprite(createTileForge().getSprite({ kind: 'unit', role, theme: 'Memory' }), PROP_SPRITE_H);
  });

  it('keys the cache by seed, material, and marker state without changing the anchor dimensions', () => {
    const forge = createTileForge();
    const key = { kind: 'floor', theme: 'Threshold', elevation: 1, surfaceSeed: 0 };
    const first = forge.getSprite(key);
    expect(forge.getSprite({ ...key })).toBe(first);
    for (const change of [{ surfaceSeed: 1 }, { surface: 'tapis' }, { danger: 'hard' }, { hidden: 'hinted' }]) {
      const next = forge.getSprite({ ...key, ...change });
      expect([next.width, next.height]).toEqual([first.width, first.height]);
      expect(next.data().equals(first.data())).toBe(false);
    }
    expectSprite(forge.getSprite({ kind: 'party', elevation: 1 }), SPRITE_H);
    forge.clear();
    const regenerated = forge.getSprite(key);
    expect(regenerated).not.toBe(first);
    expect(regenerated.data().equals(first.data())).toBe(true);
  });

  it('draws timed combat overlays and opens a transparent window in the fog', () => {
    const scene = createCanvas(320, 220);
    const ctx = scene.getContext('2d');
    const rect = [90, 40, SPRITE_W, SPRITE_H] as const;
    drawFogOfWar(ctx, 320, 220, [{ x: 160, y: 110 }], 55, 'Threshold', 300);
    expect(ctx.getImageData(160, 110, 1, 1).data[3]).toBeLessThan(8);
    expect(ctx.getImageData(12, 12, 1, 1).data[3]).toBeGreaterThan(150);
    const overlays = [
      () => drawRevealFx(ctx, ...rect, 0.4, 'Threshold', 1),
      () => drawDangerAura(ctx, ...rect, 600, 2),
      () => drawFireFx(ctx, ...rect, 600),
      () => drawStarFx(ctx, ...rect, 600),
      () => drawUnitRing(ctx, ...rect, { side: 'enemy', active: true, hp: 0.4 }, 600),
      () => drawUnitRing(ctx, ...rect, { defeated: true }, 600),
      () => drawActionPips(ctx, 160, 110, true, false, 600),
      () => drawDissolveFx(ctx, ...rect, 0.36),
      () => drawDeployFx(ctx, ...rect, 0.74),
      () => drawImpactFx(ctx, ...rect, 0.27),
      () => drawCombatGrade(ctx, 320, 220),
    ];
    for (const draw of overlays) {
      ctx.clearRect(0, 0, 320, 220);
      draw();
      expect(paintedPixels(scene)).toBeGreaterThan(0);
    }
  });
});
