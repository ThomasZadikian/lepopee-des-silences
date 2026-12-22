import { describe, expect, it } from 'vitest';
import type { Fighter } from './battle';
import { battleFigureMetrics } from './battleArtRegistry';
import { fighterPosition, projectFormation, tacticalFigureMagnification } from './formation';
import { fighterVisualHeight } from './fighterVisualScale';

function unit(figure: string, side: Fighter['side'], level = 1, slot = 0): Fighter {
  return { id: figure + slot, name: figure, figure, side, level, slot, rank: 'front', hp: 100, maxHp: 100 };
}

describe('combat figure proportions', () => {
  it('uses the supplied combat-only size and aspect without moving feet', () => {
    const hero = unit('porteur', 'ally');
    const foe = unit('echo-politesse', 'enemy');
    const fighters = [hero, foe];
    expect(fighterVisualHeight(hero, true)).toBe(1.6);
    expect(fighterVisualHeight(foe, true)).toBe(1.86);
    expect(fighterVisualHeight({ ...foe, level: 21, rarity: 'Legendary' }, true)).toBe(1.86);
    for (const [fighter, aspect] of [[hero, 473 / 481], [foe, 411 / 597]] as const) {
      const current = fighterPosition(fighters, fighter, true);
      const old = fighterPosition(fighters, fighter);
      expect(current.width / current.head).toBeCloseTo(aspect);
      expect([current.x, current.z]).toEqual([old.x, old.z]);
    }
    const normal = projectFormation(fighters, 16 / 9);
    const illustrated = projectFormation(fighters, 16 / 9, {}, undefined, true);
    expect(illustrated[hero.id]!.y).toBeLessThan(normal[hero.id]!.y);
    expect(illustrated[hero.id]!.feet).toBe(normal[hero.id]!.feet);
  });

  it('scales tall exports down and keeps their painted head anchors consistent', () => {
    const party = [unit('porteur', 'ally'), unit('mina', 'ally', 7, 1),
      unit('thomas', 'ally', 1, 2), unit('mane-canon', 'ally', 1, 3)];
    const butler = { ...unit('majordome', 'enemy', 6, 2), rank: 'back' as const };
    const waiters = [unit('porteur-plateau', 'enemy', 4), unit('porteur-plateau', 'enemy', 4, 1)];
    const stage = [...party, butler, ...waiters];
    for (const fighter of stage) {
      const pose = fighterPosition(stage, fighter);
      expect(pose.scale * pose.head).toBeCloseTo(fighterVisualHeight(fighter) * tacticalFigureMagnification);
    }
    const formerButler = battleFigureMetrics(butler.figure, butler.side);
    const formerWaiter = battleFigureMetrics(waiters[0]!.figure, 'enemy');
    expect(fighterVisualHeight(butler)).toBeLessThan(.7 * formerButler.scale * formerButler.head);
    expect(fighterVisualHeight(waiters[0]!)).toBeLessThan(.75 * formerWaiter.scale * formerWaiter.head);
    const refs = projectFormation(stage, 16 / 9);
    const height = (fighter: Fighter) => refs[fighter.id]!.feet - refs[fighter.id]!.y;
    expect(fighterVisualHeight(butler)).toBeGreaterThan(fighterVisualHeight(party[0]!));
    expect(height(butler)).toBeLessThan(height(party[0]!) * 1.75);
    expect(height(waiters[1]!)).toBeLessThan(height(party[0]!) * 1.3);
  });

  it('preserves size for the stone sentinel and actual bosses in both renderings', () => {
    const porteur = unit('porteur', 'ally', 7);
    const sentinel = unit('sentinelle-seuil', 'enemy');
    const boss = { ...unit('grand-mannequin', 'enemy'), isBoss: true };
    expect(fighterVisualHeight(sentinel)).toBeGreaterThan(1.15 * fighterVisualHeight(porteur));
    expect(fighterVisualHeight(boss)).toBeGreaterThan(fighterVisualHeight(sentinel));
  });
});
