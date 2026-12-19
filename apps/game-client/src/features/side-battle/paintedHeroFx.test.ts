import { describe, expect, it } from 'vitest';
import manifest from '../../assets/combat-fx/manifest.json';
import { paintedHeroEventVariant, paintedHeroVariant, type PaintedHeroSignal } from './paintedHeroFx';

type Row = [string, PaintedHeroSignal, string | undefined];

const examples: Row[] = [
  ['action.basic.attack', { kind: 'impact', visual: 'grimoire' }, 'book'],
  ['skill.basic.strike', { kind: 'impact', visual: 'hammer' }, 'generic'],
  ['skill.basic.strike', { kind: 'cast', visual: 'fist' }, undefined],
  ['skill.basic.strike', { kind: 'cast', visual: 'bow', missed: true }, 'bow'],
  ['action.basic.attack', { kind: 'cast', visual: 'crossbow', missed: true }, 'crossbow'],
  ['action.basic.attack', { kind: 'impact', visual: 'sword', missed: true }, undefined],
  ['action.basic.attack', { kind: 'impact', visual: 'sword', absorbed: 4 }, undefined],
  ['action.basic.attack', { kind: 'impact', visual: 'sword', absorbed: 4, cue: 'damage' }, 'sword'],
  ['action.basic.attack', { kind: 'ground', visual: 'leap' }, 'leap'],
  ['action.basic.guard', { kind: 'impact', cue: 'raise' }, 'raise'],
  ['skill.basic.guard', { kind: 'impact', absorbed: 6 }, 'catch'],
  ['skill.basic.guard', { kind: 'impact' }, undefined],
  ['skill.porteur.counter-guard', { kind: 'cast' }, 'brace'],
  ['skill.porteur.counter-guard', { kind: 'impact', cue: 'interpose' }, 'interpose'],
  ['skill.porteur.counter-guard', { kind: 'impact', absorbed: 3 }, 'absorb'],
  ['skill.porteur.counter-guard', { kind: 'impact', cue: 'cancel' }, 'cancel'],
  ['skill.porteur.counter-guard.riposte', { kind: 'impact' }, 'return'],
  ['skill.porteur.counter-guard.second-riposte', { kind: 'impact' }, 'second'],
  ['skill.porteur.counter-guard.delayed-riposte', { kind: 'impact' }, 'delayed'],
  ['skill.porteur.bond', { kind: 'cast' }, 'leap'],
  ['skill.porteur.bond', { kind: 'impact' }, 'contact'],
  ['skill.porteur.rafale', { kind: 'impact', cue: 'first' }, 'first'],
  ['skill.porteur.rafale', { kind: 'impact', cue: 'middle' }, 'middle'],
  ['skill.porteur.rafale', { kind: 'impact', cue: 'end' }, 'end'],
  ['skill.porteur.rafale', { kind: 'impact', targetIndex: 2, targetCount: 3 }, undefined],
  ['skill.porteur.rafale', { kind: 'impact', cue: 'end', missed: true }, undefined],
  ['skill.porteur.dernier-rempart', { kind: 'ground' }, 'wall'],
  ['skill.porteur.frenesie', { kind: 'status' }, undefined],
  ['skill.porteur.frenesie', { kind: 'status', effectKeys: ['talent.porteur.frenesie'] }, 'idle'],
  ['skill.porteur.frenesie', { kind: 'cast' }, 'rage'],
  ['skill.porteur.last-oath', { kind: 'ground' }, 'oath'],
  ['skill.porteur.last-oath', { kind: 'impact', cue: 'oath-cancel' }, 'cancel'],
  ['skill.porteur.last-oath.riposte', { kind: 'cast' }, 'sweep'],
  ['skill.porteur.last-oath.riposte', { kind: 'impact' }, 'contact'],
  ['skill.mina.stand-proud', { kind: 'cast' }, undefined],
  ['skill.mina.stand-proud', { kind: 'cast', cue: 'echo-prepare' }, 'strike'],
  ['skill.mina.stand-proud', { kind: 'cast', cue: 'strike', missed: true }, 'strike'],
  ['skill.mina.stand-proud', { kind: 'impact' }, undefined],
  ['skill.mina.stand-proud', { kind: 'impact', cue: 'damage' }, 'strike'],
  ['skill.mina.stand-proud', { kind: 'impact', cue: 'heal' }, 'heal'],
  ['skill.mina.miniature', { kind: 'cast' }, 'arm'],
  ['skill.mina.miniature', { kind: 'status', effectKeys: ['mina.miniature'] }, 'arm'],
  ['skill.mina.miniature', { kind: 'impact' }, undefined],
  ['skill.mina.miniature', { kind: 'impact', cue: 'miniature-detonation' }, 'detonate'],
  ['skill.mina.the-world', { kind: 'cast' }, 'stop'],
  ['skill.mina.the-world', { kind: 'status', effectKeys: ['mina.world.stop'] }, 'frozen'],
  ['skill.mina.the-world', { kind: 'release' }, undefined],
  ['skill.mina.the-world', { kind: 'release', cue: 'resume' }, 'release'],
  ['skill.mina.restoration', { kind: 'impact' }, 'strike'],
  ['skill.mina.restoration', { kind: 'cast', missed: true }, 'strike'],
  ['skill.mina.restoration', { kind: 'status' }, undefined],
  ['skill.mina.restoration', { kind: 'status', effectKeys: ['mina.diamond.immobile'] }, 'immobilized'],
  ['skill.mina.restoration', { kind: 'status', effectKeys: ['mina.diamond.immobile'], missed: true }, undefined],
  ['skill.mina.gold-experience', { kind: 'impact', cue: 'heal' }, undefined],
  ['skill.mina.gold-experience', { kind: 'impact', cue: 'gold-guard' }, 'gold-guard'],
  ['skill.mina.gold-experience', { kind: 'cast', cue: 'gold-guard' }, 'gold-guard'],
  ['skill.mina.gold-experience', { kind: 'cast', cue: 'heal' }, undefined],
  ['skill.mina.gold-experience', { kind: 'impact', effectKeys: ['mina.gold.damage'] }, 'gold-damage'],
  ['skill.mina.gold-experience', { kind: 'impact', effectKeys: ['mina.gold.heal'] }, 'gold-heal'],
  ['skill.mina.gold-experience', { kind: 'impact', cue: 'mina-return' }, 'reflect'],
  ['skill.mane.compassion', { kind: 'cast', cue: 'compassion-prepare' }, 'heal'],
  ['skill.mane.compassion', { kind: 'impact', cue: 'compassion-heal' }, 'heal'],
  ['skill.mane.compassion', { kind: 'ground', cue: 'vitrail-heal' }, 'vitrail-heal'],
  ['skill.mane.compassion', { kind: 'impact', cue: 'compassion-damage' }, 'damage'],
  ['skill.mane.compassion', { kind: 'impact', cue: 'vitrail-damage' }, 'vitrail-damage'],
  ['skill.mane.compassion', { kind: 'impact' }, undefined],
  ['skill.mane.vengeance', { kind: 'cast' }, 'watch'],
  ['skill.mane.vengeance', { kind: 'impact', cue: 'vengeance-retaliation' }, 'reaction'],
  ['skill.mane.vengeance', { kind: 'impact', effectKeys: ['mane.vengeance.armed'] }, undefined],
  ['skill.mane.pity', { kind: 'impact', cue: 'damage', lethal: true }, 'strike'],
  ['skill.mane.pity', { kind: 'impact', cue: 'recovery', lethal: true }, 'recovery'],
  ['skill.mane.pity', { kind: 'impact', cue: 'recovery' }, undefined],
  ['skill.mane.brotherly-love', { kind: 'impact', cue: 'heal' }, 'cover'],
  ['skill.mane.brotherly-love', { kind: 'status', effectKeys: ['mane.brotherly-love.guard'] }, 'support'],
  ['skill.mane.judgement', { kind: 'cast' }, 'wave'],
  ['skill.mane.judgement', { kind: 'impact', cue: 'heal', targetIndex: 0, targetCount: 2 }, 'heal'],
  ['skill.mane.judgement', { kind: 'impact', cue: 'damage', targetIndex: 1, targetCount: 2 }, 'damage'],
  ['skill.mane.judgement', { kind: 'impact' }, undefined],
  ['skill.thomas.analyst', { kind: 'cast' }, 'read'],
  ['skill.thomas.analyst', { kind: 'status', effectKeys: ['thomas.ally-protection'] }, 'protect'],
  ['skill.thomas.analyst', { kind: 'impact', effectKeys: ['thomas.analyzed'] }, 'read'],
  ['skill.thomas.analyst', { kind: 'impact', cue: 'repeat' }, 'repeat'],
  ['skill.thomas.erudition', { kind: 'cast' }, 'read'],
  ['skill.thomas.erudition', { kind: 'impact', effectKeys: ['thomas.analyzed'] }, 'read'],
  ['skill.thomas.mutual-link', { kind: 'cast' }, undefined],
  ['skill.thomas.mutual-link', { kind: 'cast', effectKeys: ['thomas.link'] }, 'link'],
  ['skill.thomas.alteration', { kind: 'status', effectKeys: ['thomas.altered-neutral'] }, 'alter'],
  ['skill.thomas.alteration', { kind: 'impact' }, undefined],
  ['skill.thomas.tactical-alert', { kind: 'impact', cue: 'alert-guard' }, 'ally'],
  ['skill.thomas.tactical-alert', { kind: 'impact', effectKeys: ['thomas.alert.weakened'] }, 'enemy'],
  ['skill.thomas.synthesis', { kind: 'impact', effectKeys: ['thomas.analyzed'] }, 'read'],
  ['skill.thomas.synthesis', { kind: 'impact', cue: 'damage' }, 'damage'],
  ['skill.thomas.synthesis', { kind: 'impact', cue: 'damage', missed: true }, undefined],
  ['skill.thomas.mutual-strike', { kind: 'impact' }, 'relay'],
  ['item.hall.butler-tea', { kind: 'cast' }, 'cast'],
  ['item.hall.butler-tea', { kind: 'impact', cue: 'heal' }, 'heal'],
  ['item.hall.butler-tea', { kind: 'status' }, undefined],
  ['skill.elise.invented', { kind: 'impact', cue: 'heal' }, undefined],
];

describe('painted hero effects', () => {
  it.each(examples)('%s / %j → %s', (key, signal, variant) => {
    expect(paintedHeroVariant(key, signal)).toBe(variant);
    if (variant !== undefined) {
      const row = manifest.actions.find(entry => entry.skillKey === key);
      expect(row?.variants.some(entry => entry.variant === variant)).toBe(true);
    }
  });

  it('only uses explicitly recognized event cues for non-skill families', () => {
    expect(paintedHeroEventVariant({ kind: 'bomb', variant: 'primary' })).toEqual({ actionId: 89, variant: 'primary' });
    expect(paintedHeroEventVariant({ kind: 'bomb', variant: 'chain' })).toBeUndefined();
    expect(paintedHeroEventVariant({ kind: 'heroic-accent', variant: 'HeroicKeptOath' })).toEqual({ actionId: 90, variant: 'HeroicKeptOath' });
    expect(paintedHeroEventVariant({ kind: 'periodic-signature', variant: 'compassion-heal' })).toEqual({ actionId: 93, variant: 'mane.compassion.regeneration' });
    expect(paintedHeroEventVariant({ kind: 'reflection-signature', variant: 'gold', phase: 'return' })).toEqual({ actionId: 94, variant: 'mina-return' });
    expect(paintedHeroEventVariant({ kind: 'reflection-signature', variant: 'watcher', phase: 'shield' })).toEqual({ actionId: 94, variant: 'watcher-shield' });
    expect(paintedHeroEventVariant({ kind: 'reflection-signature', variant: 'gold' })).toBeUndefined();
    expect(paintedHeroEventVariant({ kind: 'guard-signature', variant: 'oath-cancel' })).toEqual({ actionId: 96, variant: 'oath-cancel' });
    expect(paintedHeroEventVariant({ kind: 'transition', variant: 'wait' })).toBeUndefined();
    expect(paintedHeroEventVariant({ kind: 'transition', variant: 'ko' })).toEqual({ actionId: 100, variant: 'ko' });
  });
});
