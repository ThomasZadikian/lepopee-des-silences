import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { castTalentEffect, impactTalentEffects, talentStageImpactHold } from './talentStageEffects';

const resolve = (skillKey: string, changes: Partial<TacticalImpactDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'mane', actorName: 'Mané', skillKey, skillName: 'Technique', targetId: 'unit',
  impacts: [{ combatantId: 'unit', vitalityDelta: 0, defeated: false, missed: false, ...changes }],
});

describe('accents procéduraux des talents de Mané', () => {
  it.each([
    ['compassion', { vitalityDelta: -5 }, 'compassion-heal'],
    ['compassion', { guardAbsorbed: 7 }, 'compassion-damage'],
  ] as const)('uses the %s glyph without inventing extra gameplay targets', (key, changes, variant) => {
    const effects = impactTalentEffects(resolve(`skill.mane.${key}`, { ...changes,
      ...('appliedEffects' in changes ? {appliedEffects:[...changes.appliedEffects]} : {}) }));
    expect(effects).toEqual([{ kind: 'glyph', anchorId: 'unit', variant }]);
    expect(talentStageImpactHold(effects[0]!, true)).toBeGreaterThan(talentStageImpactHold(effects[0]!, false));
  });

  it.each([{ missed: true }, { effectiveness: 'Immune' }, { vitalityCapacityOnly: true }])(
    'does not show a glyph as a hit when %j', flags => {
      expect(impactTalentEffects(resolve('skill.mane.pity', { vitalityDelta: 1, ...flags }))).toEqual([]);
    },
  );
});


it('anchors the heroic slash to the actual attacker’s rank, not the caster whose Élan is consumed', () => {
  const skill = 'skill.porteur.last-oath';
  expect(castTalentEffect(resolve(skill))).toBeUndefined();
  expect(castTalentEffect({
    ...resolve(`${skill}.riposte`, { combatantId: 'porteur' }),
    actorId: 'porteur',
    threatenedTargetIds: ['unit', 'escort'],
  })).toEqual({ kind: 'last-oath', anchorId: 'unit', rowIds: ['unit', 'escort'] });
});


it('replays one source-to-ally accent per server-confirmed heroic guard gain', () => {
  const effects = impactTalentEffects({
    ...resolve('skill.porteur.last-oath.riposte'),
    heroicCues: [{ key: 'HeroicUnyielding', targetId: 'ally' }, { key: 'not-an-effect', targetId: 'other' }],
  });
  expect(effects).toEqual([{ kind: 'heroic-accent', anchorId: 'ally', sourceId: 'unit', variant: 'HeroicUnyielding' }]);
});

describe('choreography follows the resolved effect of the technique', () => {
  it('distinguishes Judgment’s green healing from the wave’s damage and ignores immunity', () => {
    const event = resolve('skill.mane.judgement');
    const template = event.impacts[0]!;
    event.impacts = [
      { ...template, combatantId: 'ally', vitalityDelta: -13 },
      { ...template, combatantId: 'struck', vitalityDelta: 20 },
      { ...template, combatantId: 'immune', effectiveness: 'Immune' },
    ];
    expect(castTalentEffect(event)).toEqual({ kind: 'judgement', anchorId: 'mane' });
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'skill-art', anchorId: 'ally', variant: 'mend' },
      { kind: 'skill-art', anchorId: 'struck', variant: 'wave' },
    ]);
  });

  it.each([
    ['skill.porteur.dernier-rempart', 'bastion'], ['skill.porteur.frenesie', 'frenzy'],
    ['skill.hall.plateau.service', 'tray'],
    ['skill.mina.the-world', 'binding'],
  ] as const)('gives %s a readable motif for a server-confirmed result', (key, variant) => {
    expect(impactTalentEffects(resolve(key, {
      appliedEffects: [{ key: 'applied', name: 'Appliqué', kind: 'Buff' }],
    }))).toEqual([{ kind: 'skill-art', anchorId: 'unit', variant }]);
  });

  it.each([{ vitalityDelta: 7 }, { missed: true }, { dodged: true }, { effectiveness: 'Immune' }] as const)(
    'reads the explicitly selected subject independently of damage: %j', flags => {
      const reading = {
        ...resolve('skill.thomas.analyst', { combatantId: 'incidental', ...flags }),
        targetId: 'subject',
      };
      expect(impactTalentEffects(reading)).toEqual([
        { kind: 'analyst-reading', anchorId: 'subject', readerId: 'mane' },
      ]);
    },
  );

  it('ties a mutual link to its real source and target', () => {
    expect(impactTalentEffects(resolve('skill.thomas.mutual-link', { combatantId: 'mane', appliedEffects: [{ key: 'thomas.link', name: 'Lien', kind: 'Buff' }] })))
      .toEqual([{ kind: 'thomas-signature', anchorId: 'unit', variant: 'link', sourceId: 'mane' }]);
  });

  it('transforms only the target actually carrying the confirmed Altération status', () => {
    const event = resolve('skill.thomas.alteration', {
      combatantId: 'enemy', appliedEffects: [{ key: 'thomas.altered-neutral', name: 'Altération', kind: 'StatModifier' }],
    });
    const template = event.impacts[0]!;
    event.impacts = [template, { ...template, combatantId: 'dodge', dodged: true },
      { ...template, combatantId: 'immune', effectiveness: 'Immune' },
      { ...template, combatantId: 'other', appliedEffects: [{ key: 'unrelated', name: 'Autre', kind: 'Buff' }] }];
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'thomas-signature', anchorId: 'enemy', variant: 'alteration', sourceId: 'mane' },
    ]);
  });

  it('does not link Thomas to himself or create the bond from a mark on an incidental recipient', () => {
    const link = resolve('skill.thomas.mutual-link', { combatantId: 'unit',
      appliedEffects: [{ key: 'thomas.link', name: 'Lien', kind: 'Buff' }] });
    expect(impactTalentEffects(link)).toEqual([]);
    expect(impactTalentEffects({ ...link, actorId: 'unit' })).toEqual([]);
  });

  it('does not slow the chained blows of Rafale or replace existing ground choreography', () => {
    expect(impactTalentEffects({ ...resolve('skill.porteur.rafale', { vitalityDelta: 9 }), visual: 'flurry' })).toEqual([]);
    expect(impactTalentEffects(resolve('skill.hall.watcher.lantern', { vitalityDelta: 9 }))).toEqual([]);
    expect(impactTalentEffects({ ...resolve('skill.hall.sentinel.seal.release', { vitalityDelta: 9 }), visual: 'magic' })).toEqual([]);
  });
});


describe('new spell signatures', () => {
  const status = (key: string) => [{ key, name: key, kind: 'StatModifier' }];

  it('displays the ward when Vengeance is armed, not its retaliatory burst', () => {
    expect(impactTalentEffects(resolve('skill.mane.vengeance', {
      combatantId: 'mane', appliedEffects: status('mane.vengeance.armed'),
    }))).toEqual([{ kind: 'mane-signature', anchorId: 'mane', variant: 'vengeance-armed' }]);
  });

  it('requires both the just-spent marker and a confirmed counter-hit on the attacker', () => {
    const event = resolve('action.basic.attack', { combatantId: 'mane', appliedEffects: status('mane.vengeance.spent') });
    event.actorId = 'enemy';
    const recoil = { combatantId: 'enemy', vitalityDelta: 7, defeated: false, missed: false };
    expect(impactTalentEffects(event)).toEqual([]);
    event.impacts.push(recoil);
    expect(impactTalentEffects(event)).toEqual([{ kind: 'mane-signature', anchorId: 'enemy', variant: 'vengeance-retaliation' }]);
  });

  it('specializes Pitié on confirmed damage and Amour fraternel even when only protection is applied', () => {
    expect(impactTalentEffects(resolve('skill.mane.pity', { guardAbsorbed: 7 })))
      .toEqual([{ kind: 'mane-signature', anchorId: 'unit', variant: 'pity' }]);
    expect(impactTalentEffects(resolve('skill.mane.brotherly-love', { appliedEffects: status('mane.brotherly-love.guard') })))
      .toEqual([{ kind: 'mane-signature', anchorId: 'unit', variant: 'brotherly-love' }]);
  });

  it.each([
    ['skill.mina.miniature', 'mina.miniature', 'echo-armed'],
    ['skill.mina.gold-experience', 'mina.gold.heal', 'gold-heal'],
    ['skill.mina.gold-experience', 'mina.gold.damage', 'gold-damage'],
    ['skill.mina.gold-experience', 'mina.gold.guard', 'gold-guard'],
  ])('uses the confirmed Mina variant for %s / %s', (skill, key, variant) => {
    const recipient = variant === 'gold-guard' ? 'mane' : 'unit';
    expect(impactTalentEffects(resolve(skill, { combatantId: recipient, appliedEffects: status(key) })))
      .toEqual([{ kind: 'mina-signature', anchorId: recipient, variant }]);
  });

  it.each(['erudition', 'synthesis'] as const)('reads each server-confirmed subject in %s without reading the caster', variant => {
    const event = resolve(`skill.thomas.${variant}`, { combatantId: 'first', appliedEffects: status('thomas.analyzed') });
    event.targetId = variant === 'erudition' ? 'first' : 'mane';
    event.impacts.push(
      { combatantId: 'second', vitalityDelta: 0, defeated: false, missed: false, appliedEffects: status('thomas.analyzed') },
      { combatantId: 'mane', vitalityDelta: 0, defeated: false, missed: false, guardGranted: 3 },
    );
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'analyst-reading', anchorId: 'first', readerId: 'mane', variant },
      { kind: 'analyst-reading', anchorId: 'second', readerId: 'mane', variant },
    ]);
  });
});

it('confirms the heroic cleave only at the actual recipients of contact', () => {
  const event = resolve('skill.porteur.last-oath.riposte');
  const template = event.impacts[0]!;
  event.impacts = [
    { ...template, combatantId: 'first', vitalityDelta: 23 },
    { ...template, combatantId: 'blocked', guardAbsorbed: 14 },
    { ...template, combatantId: 'immune', effectiveness: 'Immune' },
    { ...template, combatantId: 'dodged', dodged: true },
  ];
  const effects = impactTalentEffects(event);
  expect(effects).toEqual([
    { kind: 'oath-contact', anchorId: 'first' },
    { kind: 'oath-contact', anchorId: 'blocked' },
  ]);
  expect(effects.map(effect => talentStageImpactHold(effect, true))).toEqual([0, 0]);
});

describe('Sentinelle wind-up', () => {
  it('sends the wave towards the resolved or intended recipient, without inventing a contact', () => {
    const event = resolve('skill.hall.sentinel.wave', { guardAbsorbed: 7 });
    expect(castTalentEffect(event)).toEqual({ kind: 'sentinel-windup', variant: 'wave',
      anchorId: 'unit', sourceId: 'mane', contacted: true });
    const dodge = resolve('skill.hall.sentinel.wave', { dodged: true });
    expect(castTalentEffect(dodge)).toMatchObject({ variant: 'wave', anchorId: 'unit', contacted: false });
    expect(impactTalentEffects(dodge)).toEqual([]);
  });

  it('starts the lintel gesture on the attacker and never replaces an armed ground seal', () => {
    expect(castTalentEffect(resolve('skill.hall.sentinel.lintel'))).toMatchObject({
      kind: 'sentinel-windup', variant: 'lintel', sourceId: 'mane',
    });
    for (const key of ['seal', 'seal.release', 'gate', 'gate.release'])
      expect(castTalentEffect(resolve(`skill.hall.sentinel.${key}`))).toBeUndefined();
  });
});
