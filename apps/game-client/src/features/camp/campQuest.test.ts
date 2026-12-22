import {describe, expect, it} from 'vitest';
import {campObjective, campQuestStep, basileBriefing} from './campQuest';
import {approach, entrance, path, people, southExitBlocks, southExitNearby, walkable} from './camp';

describe('le fil de la mission au Camp',()=>{
  it('explore, recrute puis repasse par Basile avant les ruines',()=>{
    expect(campObjective.explore).toBe('Découvrez la zone');
    expect(campQuestStep('explore','recruitment-complete')).toBe('explore');
    const recruit=campQuestStep('explore','basile-finished');
    expect(campObjective[recruit]).toBe('Retrouvez les trois compagnons');
    expect(campQuestStep(recruit,'basile-finished')).toBe(recruit);
    const report=campQuestStep(recruit,'recruitment-complete');
    expect(campObjective[report]).toBe('Retournez voir le Maître d’œuvre Basile');
    expect(campQuestStep(report,'basile-finished')).toBe('ruins');
    expect(campQuestStep('ruins','basile-finished')).toBe('ruins');
  });

  it('adresse la consigne au nom de l’incarnation, jamais à un marqueur',()=>{
    expect(basileBriefing('  Alix  ')).toMatch(/^Alix, je suis content/);
    expect(basileBriefing('')).toMatch(/^Porteur, je suis content/);
    expect(basileBriefing('Alix')).not.toContain('${player}');
  });

  it('laisse approcher la sortie sud mais pas franchir le passage',()=>{
    const lookout=people.find(p=>p.id==='anselme')!;
    const p=approach(lookout);
    expect(southExitNearby(p)).toBe(true);
    expect(path(entrance,p).length).toBeGreaterThan(0);
    const exit={x:116,y:866};
    expect(southExitBlocks(exit)).toBe(true);
    expect(walkable(exit)).toBe(false);
    expect(southExitNearby({x:152,y:600})).toBe(false);
  });
});
