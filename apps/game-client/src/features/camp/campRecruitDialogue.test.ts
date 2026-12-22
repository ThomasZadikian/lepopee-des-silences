import {describe, expect, it} from 'vitest';
import {earlyRastreDialogue, hizumiRecruitDialogue} from './campRecruitDialogue';

describe('les répliques de recrutement du Camp',()=>{
  it('alterne les locuteurs et emploie le prénom choisi aux deux endroits',()=>{
    const lines=hizumiRecruitDialogue('  Alix  ');
    expect(lines.map(line=>line.speaker)).toEqual(Array.from({length:10},(_,i)=>i%2?'mane':'porteur'));
    expect(lines.filter(line=>line.text.includes('Alix'))).toEqual([lines[2],lines[7]]);
    expect(lines.at(-1)?.text).toBe('Soit. Alors hâtons-nous d’aller les chercher.');
    expect(hizumiRecruitDialogue('')[2]?.text).toContain('Je m’appelle Porteur.');
  });

  it('laisse parler Mina puis Satyr lors de la visite anticipée',()=>{
    expect(earlyRastreDialogue.map(line=>line.speaker)).toEqual(['mina','thomas']);
  });
});
