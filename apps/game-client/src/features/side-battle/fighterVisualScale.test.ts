import { describe, expect, it } from 'vitest';
import type { Fighter } from './battle';
import { battleFigureMetrics } from './battleArtRegistry';
import { fighterPosition, projectFormation } from './formation';
import { fighterVisualHeight, openingPortraitFit, openingPortraitSize } from './fighterVisualScale';

function unit(figure: string, side: Fighter['side'], level = 1, slot = 0): Fighter {
  return { id: figure + slot, name: figure, figure, side, level, slot, rank: 'front', hp: 100, maxHp: 100 };
}

describe('combat figure proportions', () => {
  it('scales tall exports down and keeps their painted head anchors consistent', () => {
    const party = [unit('porteur', 'ally'), unit('mina', 'ally', 7, 1),
      unit('thomas', 'ally', 1, 2), unit('mane-canon', 'ally', 1, 3)];
    const butler = { ...unit('majordome', 'enemy', 6, 2), rank: 'back' as const };
    const waiters = [unit('porteur-plateau', 'enemy', 4), unit('porteur-plateau', 'enemy', 4, 1)];
    const stage = [...party, butler, ...waiters];
    for (const fighter of stage) {
      const pose = fighterPosition(stage, fighter);
      expect(pose.scale * pose.head).toBeCloseTo(fighterVisualHeight(fighter));
    }
    const formerButler = battleFigureMetrics(butler.figure, butler.side);
    const formerWaiter = battleFigureMetrics(waiters[0]!.figure, 'enemy');
    expect(fighterVisualHeight(butler)).toBeLessThan(.7 * formerButler.scale * formerButler.head * 1.5);
    expect(fighterVisualHeight(waiters[0]!)).toBeLessThan(.75 * formerWaiter.scale * formerWaiter.head * 1.3);
    const refs = projectFormation(stage, 16 / 9);
    const height = (fighter: Fighter) => refs[fighter.id]!.feet - refs[fighter.id]!.y;
    expect(height(butler)).toBeGreaterThan(height(party[0]!));
    expect(height(butler)).toBeLessThan(height(party[0]!) * 1.75);
    expect(height(waiters[1]!)).toBeLessThan(height(party[0]!) * 1.3);
  });

  it('preserves size for the stone sentinel and actual bosses in both renderings', () => {
    const porteur = unit('porteur', 'ally', 7);
    const sentinel = unit('sentinelle-seuil', 'enemy');
    const boss = { ...unit('grand-mannequin', 'enemy'), isBoss: true };
    expect(fighterVisualHeight(sentinel)).toBeGreaterThan(1.15 * fighterVisualHeight(porteur));
    expect(fighterVisualHeight(boss)).toBeGreaterThan(fighterVisualHeight(sentinel));
    expect(openingPortraitSize(sentinel).height).toBeGreaterThan(openingPortraitSize(porteur).height);
    expect(openingPortraitSize(sentinel).width).toBeGreaterThan(openingPortraitSize(porteur).width);
    expect(openingPortraitSize({ ...sentinel, rank: 'back', rarity: 'Legendary' })).toEqual(openingPortraitSize(sentinel));
    expect(openingPortraitSize({ ...porteur, level: 1 })).toEqual(openingPortraitSize(porteur));
  });

  it('fits the same tallest portrait and widest camp regardless of the sides’ position', () => {
    const heroes = [unit('porteur', 'ally'), unit('mina', 'ally'), unit('thomas', 'ally'), unit('mane-canon', 'ally')];
    const enemies = [unit('sentinelle-seuil', 'enemy', 7), unit('veilleur-lanterne', 'enemy', 6),
      unit('porteur-plateau', 'enemy', 5)];
    const budget = openingPortraitFit([heroes, enemies]);
    expect(budget.height).toBeCloseTo(fighterVisualHeight(enemies[0]!));
    expect(budget.width).toBeGreaterThan(budget.height);
    expect(openingPortraitFit([enemies, heroes])).toEqual(budget);
  });
});
