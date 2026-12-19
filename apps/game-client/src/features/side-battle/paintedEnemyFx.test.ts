import { describe, expect, it } from 'vitest';
import manifests from '../../assets/combat-fx/manifest.json';
import { paintedEnemyEffectKeys, paintedEnemyGrandServiceSecondary, paintedEnemyVariant, type PaintedEnemySignal } from './paintedEnemyFx';

const watcher = 'skill.hall.watcher.';
const plateau = 'skill.hall.plateau.';
const sentinel = 'skill.hall.sentinel.';
const butler = 'skill.hall.butler.';
const dummy = 'skill.training.dummy.';
const boss = 'skill.training.boss.';

describe('painted enemy effect planning', () => {
  it('addresses all 57 authored Hall, Palier and workshop rows, using only variants present in the shipped manifest', () => {
    const rows = manifests.actions.filter(row => row.id >= 32 && row.id <= 88);
    expect(rows).toHaveLength(57);
    for (const row of rows) {
      expect(row.skillKey).toBeTruthy();
      const effectKeys = [row.skillKey + ':StatModifier', row.skillKey + ':Silence', 'hall.sentinel.slow',
        'hall.watcher.grace', 'hall.watcher.sight', 'hall.watcher.sentence'];
      const signals: PaintedEnemySignal[] = [
        { kind: 'cast' }, { kind: 'cast', cue: 'rise' }, { kind: 'cast', visual: 'spin-last' },
        { kind: 'impact' }, { kind: 'impact', visual: 'staff' }, { kind: 'impact', cue: 'guard-granted' },
        { kind: 'status', effectKeys }, { kind: 'status', effectKeys: ['training.boss.rotation.slow'] },
        { kind: 'spawn' }, { kind: 'ground' }, { kind: 'ground', cue: 'mark' }, { kind: 'ground', cue: 'release' },
      ];
      const chosen = signals.map(signal => paintedEnemyVariant(row.skillKey!, signal))
        .filter((variant): variant is string => !!variant);
      expect(chosen, row.skillKey ?? '').not.toHaveLength(0);
      expect(chosen.every(variant => row.variants.some(item => item.variant === variant)), row.skillKey ?? '').toBe(true);
    }
  });

  it('lets a shot travel but hides confirmation when it misses', () => {
    expect(paintedEnemyVariant(plateau + 'service', { kind: 'cast', missed: true })).toBe('throw');
    expect(paintedEnemyVariant(plateau + 'service', { kind: 'impact', missed: true })).toBeUndefined();
    expect(paintedEnemyVariant(watcher + 'attack', { kind: 'impact', absorbed: 5 })).toBe('strike');
    expect(paintedEnemyVariant('unknown', { kind: 'impact' })).toBeUndefined();
  });

  it('keeps Guard break, Sentence, Grace and blue-fire ticks tied to a confirmed cue', () => {
    expect(paintedEnemyVariant(plateau + 'revers', { kind: 'impact', absorbed: 8 })).toBe('melee');
    expect(paintedEnemyVariant(plateau + 'revers', { kind: 'impact', absorbed: 8, cue: 'guard-break' })).toBe('break');
    expect(paintedEnemyVariant(watcher + 'inquisition', { kind: 'status', effectKeys: ['hall.watcher.inquisition'] })).toBeUndefined();
    expect(paintedEnemyVariant(watcher + 'inquisition', { kind: 'status', effectKeys: ['hall.watcher.sentence'] })).toBe('sentence');
    expect(paintedEnemyVariant(watcher + 'vigil', { kind: 'status', lethal: true })).toBeUndefined();
    expect(paintedEnemyVariant(watcher + 'vigil', { kind: 'status', effectKeys: ['hall.watcher.grace'] })).toBe('grace');
    expect(paintedEnemyVariant(watcher + 'lantern', { kind: 'status', effectKeys: ['hall.watcher.blue-fire'] })).toBeUndefined();
    expect(paintedEnemyVariant(watcher + 'lantern', { kind: 'impact', cue: 'tick', effectKeys: ['hall.watcher.blue-fire'] })).toBe('tick');
    expect(paintedEnemyVariant(watcher + 'ward', { kind: 'impact', cue: 'reflect-return' })).toBe('reflect');
    expect(paintedEnemyVariant(watcher + 'sight', { kind: 'release', cue: 'watcher-pull' })).toBe('pull');
  });

  it('does not use impact order alone for a plate rebound', () => {
    expect(paintedEnemyVariant(plateau + 'grand-service', { kind: 'impact', targetIndex: 1, targetCount: 2 })).toBeUndefined();
    expect(paintedEnemyVariant(plateau + 'grand-service', { kind: 'impact', targetIndex: 1, cue: 'rebounce' })).toBe('bounce');
    const event = { skillKey: plateau + 'grand-service', actorId: 'waiter', targetId: 'mina',
      threatenedTargetIds: ['mina', 'mane'], impacts: [
        { combatantId: 'mina', vitalityDelta: 0, guardAbsorbed: 7, missed: false, defeated: false },
        { combatantId: 'porteur', vitalityDelta: 3, sharedProtectionFor: ['mina'], missed: false, defeated: false },
        { combatantId: 'mane', vitalityDelta: 2, missed: false, defeated: false },
      ] };
    expect(paintedEnemyGrandServiceSecondary(event)).toBe('mane');
    expect(paintedEnemyGrandServiceSecondary({ ...event, threatenedTargetIds: ['mina'] })).toBeUndefined();
    expect(paintedEnemyGrandServiceSecondary({ ...event, impacts: event.impacts.slice(0, 2) })).toBeUndefined();
    expect(paintedEnemyGrandServiceSecondary({ ...event, impacts: [
      { combatantId: 'mina', vitalityDelta: 0, missed: true, defeated: false }, ...event.impacts.slice(1),
    ] })).toBe('mane'); // The engine resolved the next target independently.
    expect(paintedEnemyVariant(plateau + 'grand-service', { kind: 'impact', cue: 'rebounce', missed: true })).toBeUndefined();
  });

  it('handles the Sceau and Porte as ground beats with explicitly armed and released phases', () => {
    for (const style of ['seal', 'gate']) {
      const prep = sentinel + style, release = prep + '.release';
      expect(paintedEnemyVariant(prep, { kind: 'cast' })).toBeUndefined();
      expect(paintedEnemyVariant(prep, { kind: 'ground' })).toBeUndefined();
      expect(paintedEnemyVariant(prep, { kind: 'ground', cue: 'mark' })).toBe('mark');
      expect(paintedEnemyVariant(prep, { kind: 'ground', cue: 'wait' })).toBe('wait');
      expect(paintedEnemyVariant(release, { kind: 'ground', cue: 'release' })).toBe(style === 'seal' ? 'break' : 'release');
      expect(paintedEnemyVariant(release, { kind: 'impact', missed: true })).toBeUndefined();
      expect(paintedEnemyVariant(release, { kind: 'impact' })).toBe('contact');
    }
  });

  it('separates the butler’s healing, buffs, exposure and real reinforcements', () => {
    expect(paintedEnemyVariant(butler + 'tea', { kind: 'impact' })).toBeUndefined();
    expect(paintedEnemyVariant(butler + 'tea', { kind: 'impact', cue: 'healed' })).toBe('heal');
    expect(paintedEnemyVariant(butler + 'tea', { kind: 'impact', cue: 'hurt' })).toBe('burn');
    expect(paintedEnemyVariant(butler + 'tea', { kind: 'status', effectKeys: ['hall.butler.tea-exposure'] })).toBe('expose');
    expect(paintedEnemyVariant(butler + 'bow-fear', { kind: 'cast', cue: 'wave' })).toBe('wave');
    expect(paintedEnemyVariant(butler + 'bow-fear', { kind: 'status', effectKeys: ['hall.butler.inspired'] })).toBe('buff');
    expect(paintedEnemyVariant(butler + 'call', { kind: 'cast' })).toBe('call');
    expect(paintedEnemyVariant(butler + 'call', { kind: 'impact', targetCount: 1 })).toBeUndefined();
    expect(paintedEnemyVariant(butler + 'call', { kind: 'spawn' })).toBe('spawn');
  });

  it('takes the Himlit script from its own events and not from elapsed time', () => {
    const rewrite = 'skill.hall.himlit.rewrite';
    expect(paintedEnemyVariant(rewrite, { kind: 'cast' })).toBeUndefined();
    expect(paintedEnemyVariant(rewrite, { kind: 'cast', cue: 'rise' })).toBe('rise');
    expect(paintedEnemyVariant(rewrite, { kind: 'cast', cue: 'summon' })).toBe('summon');
    expect(paintedEnemyVariant(rewrite, { kind: 'impact', cue: 'distort' })).toBe('distort');
    expect(paintedEnemyVariant(rewrite, { kind: 'status', cue: 'dialogue' })).toBe('dialogue');
    expect(paintedEnemyVariant(rewrite, { kind: 'release', cue: 'final' })).toBe('final');
    expect(paintedEnemyVariant(rewrite, { kind: 'release', cue: 'complete' })).toBe('release');
  });

  it('uses the training loadout and wire motion, not the skill string, for spring and spin', () => {
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'impact' })).toBeUndefined();
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'impact', visual: 'staff' })).toBe('effroi');
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'impact', visual: 'fist' })).toBe('rupture');
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'impact', visual: 'guard' })).toBeUndefined();
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'status', cue: 'guard-granted' })).toBe('denial');
    expect(paintedEnemyVariant(dummy + 'spring', { kind: 'status', effectKeys: ['skill.training.dummy.hesitation'] })).toBe('slow');
    for (const [visual, variant] of [['spin', 'start'], ['spin-hit', 'continue'], ['spin-last', 'end']]) {
      expect(paintedEnemyVariant(boss + 'rotation', { kind: 'cast', visual })).toBe(variant);
    }
    expect(paintedEnemyVariant(boss + 'rotation', { kind: 'cast', targetIndex: 2, targetCount: 3 })).toBeUndefined();
    expect(paintedEnemyVariant(boss + 'rotation', { kind: 'impact', missed: true })).toBeUndefined();
  });

  it('does not show Palier debuffs if they were not applied, including unconfirmed Silence', () => {
    expect(paintedEnemyVariant('canon.skill.marge-blanche', { kind: 'impact' })).toBeUndefined();
    expect(paintedEnemyVariant('canon.skill.marge-blanche', { kind: 'status', effectKeys: ['canon.skill.marge-blanche:StatModifier'] })).toBe('weaken');
    expect(paintedEnemyVariant('canon.skill.se-taire', { kind: 'status' })).toBeUndefined();
    expect(paintedEnemyVariant('canon.skill.se-taire', { kind: 'status', effectKeys: ['canon.skill.se-taire:Silence'] })).toBe('silence');
    expect(paintedEnemyVariant('canon.skill.lecture-des-silences', { kind: 'impact' })).toBe('silence'); // rubric includes ink hit
  });

  it('reads only new, changed or explicitly applied status effects, not active snapshots', () => {
    const sentence = { key: 'hall.watcher.sentence', magnitude: 4, name: 'Sentence', kind: 'StatModifier' };
    const impact = {
      nonVitalityEffectsBefore: [sentence],
      nonVitalityEffectsAfter: [sentence, { ...sentence, key: 'fresh' }],
      appliedEffects: [{ key: 'applied', name: 'Sceau', kind: 'StatModifier' }],
    };
    expect(paintedEnemyEffectKeys(impact)).toEqual(['applied', 'fresh']);
    expect(paintedEnemyEffectKeys({ ...impact, nonVitalityEffectsAfter: [{ ...sentence, magnitude: 8 }] })).toEqual(['applied', sentence.key]);
  });
});
