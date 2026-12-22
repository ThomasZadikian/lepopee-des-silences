import {describe, expect, it} from 'vitest';
import {campObjective, campQuestStep, basileBriefing} from './campQuest';
import {approach, entrance, path, people, southExitBlocks, southExitNearby, walkable} from './camp';

describe('le fil de la mission au Camp',()=>{
  it('impose Basile, puis Hizumi, puis la fratrie avant le retour à Basile',()=>{
    expect(campObjective.explore).toBe('Découvrez la zone');
    expect(campQuestStep('explore','hizumi-finished')).toBe('explore');
    const hizumi=campQuestStep('explore','basile-finished');
    expect(campObjective[hizumi]).toBe('Recrutez Hizumi');
    expect(campQuestStep(hizumi,'recruitment-complete')).toBe(hizumi);
    const siblings=campQuestStep(hizumi,'hizumi-finished');
    expect(campObjective[siblings]).toBe('Recrutez Satyr et Mina');
    expect(campQuestStep(siblings,'hizumi-finished')).toBe(siblings);
    const report=campQuestStep(siblings,'recruitment-complete');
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
