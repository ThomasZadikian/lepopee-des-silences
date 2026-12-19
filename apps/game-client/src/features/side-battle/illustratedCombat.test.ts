import { describe, expect, it } from 'vitest';
import { battleArtMissing, fighterIllustration, illustratedCombat, illustratedFootPivot } from './illustratedCombat';

describe('the illustrated battle cast', () => {
  it('resolves the four heroes and nine enemies without borrowing a portrait or a map sprite', () => {
    const allies = ['porteur', 'mina', 'thomas', 'mane-canon'] as const;
    const foes = ['majordome', 'sentinelle-seuil', 'porteur-plateau', 'himlit', 'veilleur-tapis',
      'veilleur-lanterne', 'copiste-aveugle', 'page-inachevee', 'echo-politesse'] as const;
    for (const [figures, side, opposite] of [[allies, 'ally', 'enemy'], [foes, 'enemy', 'ally']] as const) {
      for (const figure of figures) {
        expect(illustratedCombat(figure, side)?.combatUrl).toContain(`/art/${figure}.webp`);
        expect(illustratedCombat(figure, opposite)).toBeUndefined();
      }
    }
    expect(illustratedCombat('tome-ouvert', 'enemy')).toBeUndefined(); // independently animated
    expect(illustratedCombat('unknown-enemy', 'enemy')).toBeUndefined();
    expect(fighterIllustration({ figure: 'porteur', side: 'ally', sourceKey: 'fixture.hero.unknown' })).toBeUndefined();
    expect(fighterIllustration({ figure: 'porteur', side: 'ally', sourceKey: 'archetype.porteur' })).toBeDefined();
    expect(illustratedFootPivot).toEqual([.5, 1]);
  });

  it('reports an unmapped source identity without mistaking the animated Tome for missing art', () => {
    expect(battleArtMissing({ figure: 'porteur', side: 'ally', sourceKey: 'fixture.hero.unknown' })).toBe(true);
    expect(battleArtMissing({ figure: 'unknown-enemy', side: 'enemy', sourceKey: 'canon.enemy.future' })).toBe(true);
    expect(battleArtMissing({ figure: 'tome-ouvert', side: 'enemy', sourceKey: 'boss.tome-ouvert' })).toBe(false);
    expect(battleArtMissing({ figure: 'porteur', side: 'ally', sourceKey: 'player.self' })).toBe(false);
  });

  it('keeps waiting postures stable, and lets only the pose owner swap to a special frame', () => {
    expect(illustratedCombat('mina')?.idle).toBe('still');
    expect(illustratedCombat('copiste-aveugle')?.idle).toBe('still');
    expect(illustratedCombat('echo-politesse')?.idle).toBe('drift');
    expect(illustratedCombat('page-inachevee')?.idle).toBe('flutter');
    expect(illustratedCombat('majordome', 'enemy', 'majordome-reverence')?.combatUrl)
      .toContain('/art/majordome-reverence.webp');
    expect(illustratedCombat('himlit', 'enemy', 'majordome-reverence')).toBe(illustratedCombat('himlit', 'enemy'));
    expect(illustratedCombat('mina', 'ally', 'majordome-reverence')).toBe(illustratedCombat('mina', 'ally'));
  });
});
