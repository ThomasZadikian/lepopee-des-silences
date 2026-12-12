import { ShaderMaterial, type Scene, type WebGLRenderer, type WebGLRenderTarget } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { battleFigureFor } from '../side-battle/battleArtRegistry';
import { profileDesigns } from '../side-battle/figureProfiles';
import { createHallProjectionArt, hallCombatFigure } from './hallProjectionArt';

describe('Projection du Hall', () => {
  it.each([
    ['veilleur', 'canon.enemy.veilleur-tapis'],
    ['canon.enemy.majordome', 'canon.enemy.majordome'],
    ['sentinelle', 'canon.enemy.sentinelle-seuil'],
    ['porteur-plateau', 'canon.enemy.porteur-plateau'],
    ['viper', 'canon.enemy.imperatrice-vipere'],
  ])('reuses the exact profile layers used in combat for %s', (asset, sourceKey) => {
    const art = createHallProjectionArt();
    try {
      const expected = battleFigureFor(sourceKey, 'enemy');
      expect(hallCombatFigure(asset)).toBe(expected);
      const root = art.figure(asset);
      expect(root).toBeDefined();
      for (const layer of profileDesigns[expected]!.layers) {
        expect(root?.getObjectByName(layer.name)).toBeDefined();
      }
    } finally { art.dispose(); }
  });

  it('smooths the zoomed architecture when refreshing its cache, not on animation frames', () => {
    const art = createHallProjectionArt();
    let target: WebGLRenderTarget | null = null;
    const draws: { target: WebGLRenderTarget | null; scene: Scene }[] = [];
    const renderer = {
      setRenderTarget: (value: WebGLRenderTarget | null) => { target = value; },
      clear: vi.fn(),
      clearDepth: vi.fn(),
      render: (scene: Scene) => { draws.push({ target, scene }); },
    } as unknown as WebGLRenderer;
    try {
      art.resize(renderer, 1366, 575, 1.55);
      const [geometry, filtered, mask] = draws;
      expect(geometry?.target?.depthTexture).toBeDefined();
      expect(filtered?.target?.depthBuffer).toBe(false);
      expect(filtered?.target?.width).toBe(2117);
      expect(filtered?.target?.height).toBe(891);
      const filter = filtered?.scene.children[0] as unknown as { material: ShaderMaterial };
      expect(filter.material.uniforms.tDiffuse?.value).toBe(geometry?.target?.texture);
      expect(filter.material.uniforms.resolution?.value.toArray()).toEqual([1 / 2117, 1 / 891]);
      expect(mask?.target?.width).toBe(683);

      draws.length = 0;
      art.render(renderer, 100, true);
      art.render(renderer, 200, true);
      expect(draws).toHaveLength(4);
      expect(draws.every(draw => draw.target === null)).toBe(true);
      const composite = draws[0]!.scene.children[0] as unknown as { material: ShaderMaterial };
      expect(composite.material.uniforms.architectureColor?.value).toBe(filtered?.target?.texture);

      draws.length = 0;
      art.render(renderer, 250, true, false);
      expect(draws.filter(draw => draw.target)).toHaveLength(2);
      expect(draws[1]!.target).toBe(filtered?.target);
    } finally { art.dispose(); }
  });

  it('creates dialogue miniatures separately rather than presenting a combat enemy as an NPC', () => {
    const art = createHallProjectionArt();
    try {
      expect(hallCombatFigure('majordome')).toBeUndefined();
      expect(hallCombatFigure('marchand')).toBeUndefined();
      const host = art.figure('majordome');
      const merchant = art.figure('marchand');
      expect(host?.children.length).toBeGreaterThan(10);
      expect(merchant?.children.length).toBeGreaterThan(10);
      expect(host?.getObjectByName('tasse du Majordome')).toBeDefined();
      expect(merchant?.getObjectByName('sac du marchand')).toBeDefined();
      expect(art.figure('the')).toBeUndefined();
    } finally { art.dispose(); }
  });
});
