import { describe, expect, it, vi } from 'vitest';
import { NearestFilter, Texture, TextureLoader } from 'three';
import { createHallPixelActors, hallSector, mapPose } from '../infinite-way/hallPixelActors';
import { hallCombatFrame, hallCombatSheet } from './hallPixelMotion';
import { createPalierCombatFigures } from './palierCombatFigures';

describe('Hall pixel art', () => {
  it('wraps all eight headings and holds the last view near a seam', () => {
    for (let i = 0; i < 8; i++) {
      expect(hallSector((i - 8) * Math.PI / 4)).toBe(i);
      expect(hallSector((i + .52) * Math.PI / 4, i)).toBe(i);
      expect(hallSector((i + .6) * Math.PI / 4, i)).toBe((i + 1) % 8);
      const walk = [0,.11,.21,.31].map(t => mapPose(i, t, true));
      expect(new Set(walk).size).toBe(4);
      expect(walk.every(frame => frame >= 0 && frame < 24)).toBe(true);
    }
    expect(mapPose(3, 0, true)).toBe(20);
    expect(mapPose(5, 0, false)).toBe(16);
  });

  it('keeps contact at .54 and times recoil independently of the cast', () => {
    const cue = { actor: 'a', target: 'b', action: 'strike', message: '' } as const;
    const frame = (p: number, age = Infinity) => hallCombatFrame('mina', 0, cue, p, age);
    expect([0,.14,.28,.38,.47,.54,.68,.8,1].map(p => frame(p))).toEqual([4,5,6,7,8,9,10,11,0]);
    expect([0,42,145,245,350].map(age => frame(1, age))).toEqual([12,13,14,15,0]);
    expect(hallCombatFrame('mina', 0, undefined, .54, Infinity)).toBe(0);
  });

  it('shares textures, mirrors diagonals and freezes the neutral cell with motion disabled', () => {
    const texture = new Texture<HTMLImageElement>();
    const load = vi.spyOn(TextureLoader.prototype, 'load').mockReturnValue(texture);
    const dispose = vi.spyOn(texture, 'dispose');
    const actors = createHallPixelActors(vi.fn(), vi.fn());
    try {
      for (const name of ['mina','thomas','porteur','mane-canon']) {
        const actor = actors.make(name, 1)!;
        actors.make(name, 1);
        actor.animate(-Math.PI * .75, .2, true, false);
        expect(actor.card.children[0]!.scale.x).toBe(-1);
        expect(actor.card.children[0]!.position.y).toBe(0);
        actor.animate(Math.PI * .75, .2, true, true);
        expect(actor.card.children[0]!.scale.x).toBe(1);
      }
      expect(load).toHaveBeenCalledTimes(4);
      expect(texture.magFilter).toBe(NearestFilter);
    } finally { actors.dispose(); load.mockRestore(); }
    expect(dispose).toHaveBeenCalledTimes(4);
  });

  it('only enables animated figures in Hall combat', () => {
    const load = vi.spyOn(TextureLoader.prototype, 'load').mockImplementation(() => new Texture<HTMLImageElement>());
    const figures = createPalierCombatFigures(vi.fn());
    try {
      for (const name of ['mina','thomas','porteur','mane-canon','sentinelle-seuil','veilleur-tapis','veilleur-lanterne','himlit','majordome','porteur-plateau']) {
        expect(hallCombatSheet(name)?.url).toBeTruthy();
        const figure = figures.make(name, ['mina','thomas','porteur','mane-canon'].includes(name) ? 'ally' : 'enemy', 1, false, true);
        expect(figure?.kind === 'illustration' && figure.setFrame, name).toBeTypeOf('function');
      }
      const other = figures.make('mina','ally',1);
      expect(other?.kind === 'illustration' && other.setFrame).toBeUndefined();
      expect(hallCombatSheet('copiste-aveugle')).toBeUndefined();
    } finally { figures.dispose(); load.mockRestore(); }
  });
});
