import { describe, expect, it } from 'vitest';
import { battleFigureFor, battleFigureIsBoss } from './battleArtRegistry';
import { enemyPortrait } from './enemyPortraits';
import { palierCombatBackdropUrl, palierEnemyVisual, TOME_FIGURE } from './palierCombatArt';

describe('the Palier combat art contract', () => {
  it.each([
    ['canon.enemy.copiste-aveugle', 'copiste-aveugle', 'copiste'],
    ['canon.enemy.page-inachevee', 'page-inachevee', 'page'],
    ['canon.enemy.echo-politesse', 'echo-politesse', 'echo'],
  ])('routes %s and catalogue variants to both of its supplied cards and to its own portraits', (key, figure, stem) => {
    expect(battleFigureFor(key, 'enemy')).toBe(figure);
    expect(battleFigureFor('generated-unit', 'enemy', key)).toBe(figure);
    expect(palierEnemyVisual(figure)).toMatchObject({
      combatUrl: expect.stringContaining(`${stem}-combat.png`),
      mapUrl: expect.stringContaining(`${stem}-carte.png`),
    });
    expect(enemyPortrait(figure)).toMatchObject({
      face: expect.stringContaining(`${stem}-face.webp`),
      figure: expect.stringContaining(`${stem}-figure.webp`),
    });
  });
  it('uses the V2 archives and never gives a static creature card to the animated Tome', () => {
    expect(palierCombatBackdropUrl).toContain('/assets/palier/archives.webp');
    expect(battleFigureFor('boss.tome-ouvert', 'enemy')).toBe(TOME_FIGURE);
    expect(battleFigureIsBoss(TOME_FIGURE, '')).toBe(true);
    expect(palierEnemyVisual(TOME_FIGURE)).toBeUndefined();
    expect(palierEnemyVisual('porteur-plateau')).toBeUndefined();
    expect(enemyPortrait(TOME_FIGURE)?.figure).toContain('tome-figure.webp');
  });
});
