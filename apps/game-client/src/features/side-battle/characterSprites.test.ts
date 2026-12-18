import { describe, expect, it } from 'vitest';
import { battleFigureFor, battleEnemyFigureFor } from './battleArtRegistry';
import characterCast from './characterCast.json';
import { characterAtlas, spriteFrames } from './characterSprites';

describe('Atlas pixel art des personnages', () => {
  it('keeps the submitted exact views in the three-column atlas', () => {
    expect(spriteFrames.E).toEqual([128, 0]);
    expect(spriteFrames.W).toEqual([128, 64]);
    expect(spriteFrames.SE).toEqual([64, 0]);
  });

  it('only admits the explicit Hall roster; an art file alone does not publish an identity', () => {
    const hall = ['porteur', 'mina', 'mane-canon', 'thomas', 'himlit', 'veilleur-tapis', 'veilleur-lanterne',
      'porteur-plateau', 'sentinelle-seuil', 'majordome', 'marchand'];
    expect(Object.entries(characterCast).filter(([, entry]) => entry.scope === 'hall').map(([key]) => key).sort())
      .toEqual([...hall].sort());
    for (const [key, entry] of Object.entries(characterCast)) {
      if (entry.scope === 'hall') expect(characterAtlas(key)).toMatch(/\.png/);
      else expect(characterAtlas(key), key).toBeUndefined();
    }
    const bundled = Object.keys(import.meta.glob('../../assets/character-sprites/*.png'))
      .map(path => path.split('/').at(-1)?.replace(/\.png$/, '')).sort();
    expect(bundled).toEqual([...hall].sort());
  });

  it('keeps canonical silhouette and portrait resolution independent of atlas eligibility', () => {
    expect(battleFigureFor('character.elise', 'ally')).toBe('elise-canon');
    expect(battleFigureFor('character.john', 'ally')).toBe('john');
    expect(battleEnemyFigureFor('developer.enemy.rare-training-dummy', undefined)).toBe('training-dummy');
    expect(battleEnemyFigureFor('canon.enemy.veilleur-tapis', undefined, [{ key: 'skill.hall.watcher.lantern' }]))
      .toBe('veilleur-lanterne');
    expect(characterAtlas('elise-canon')).toBeUndefined();
    expect(characterAtlas('training-dummy')).toBeUndefined();
    expect(characterAtlas('veilleur-lanterne')).toMatch(/\.png/);
  });
});
