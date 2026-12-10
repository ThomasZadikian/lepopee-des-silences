import { describe, expect, it } from 'vitest';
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
