import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { makeBattleFixture } from './battle.fixture';
import { journalEvent } from './battleJournal';

const sample: TacticalCombatEventDto = {
  kind: 'Skill', actorId: 'caster', actorName: 'Éclat', skillKey: 'skill', skillName: 'Vague',
  targetId: 'center', impacts: [],
};
const [base] = makeBattleFixture().fighters;
const fighters = [
  { ...base!, id: 'caster', name: 'Éclat', side: 'enemy' as const },
  { ...base!, id: 'center', name: 'Veilleur' },
  { ...base!, id: 'zone', name: 'Veilleur' },
];

describe('journal détaillé', () => {
  it('groups a spell’s actual results by target and distinguishes matching names', () => {
    const entry = journalEvent({ ...sample, impacts: [
      { combatantId: 'center', vitalityDelta: 0, missed: false, defeated: false, effectiveness: 'Immune' },
      { combatantId: 'zone', vitalityDelta: 12, missed: false, defeated: false,
        effectiveness: 'Weak', guardAbsorbed: 3, appliedEffects: [{ key: 'p', name: 'Venin', kind: 'DamageOverTime' }] },
    ] }, fighters, 'Vague', 'center');
    expect(entry).toMatchObject({
      actor: 'Éclat', side: 'enemy', action: 'Vague', target: 'Veilleur 1',
      results: [
        { target: 'Veilleur 1', effects: [{ text: 'Immunisé' }] },
        { target: 'Veilleur 2', effects: [{ text: '−12 PV' }, { text: '3 absorbés par la garde' },
          { text: 'Super efficace' }, { text: 'Effet : Venin' }] },
      ],
    });
  });
  it('keeps a failed aim distinct from a dodge in a multi-target attack', () => {
    const impacts = [
      { combatantId: 'center', vitalityDelta: 0, missed: true, defeated: false },
      { combatantId: 'zone', vitalityDelta: 0, missed: false, defeated: false, dodged: true },
    ];
    const entry = journalEvent({ ...sample, impacts }, fighters, 'Vague', 'center');
    expect(entry.results).toEqual([
      { target: 'Veilleur 1', effects: [{ text: 'Raté', tone: 'note' }] },
      { target: 'Veilleur 2', effects: [{ text: 'Esquivé', tone: 'note' }] },
    ]);
  });
  it('attributes a periodic effect to its recorded source, not its recipient', () => {
    const entry = journalEvent({ ...sample, kind: 'Tick', actorId: 'center', impacts: [
      { combatantId: 'center', vitalityDelta: 5, missed: false, defeated: true,
        periodicEffect: { name: 'Venin', sourceIds: ['caster'] } },
    ] }, fighters, 'Effet en cours', 'center');
    expect(entry).toMatchObject({
      actor: 'Effet périodique', side: 'neutral',
      results: [{ target: 'Veilleur 1', cause: 'Venin · source : Éclat', effects: [
        { text: '−5 PV' }, { text: 'K.-O.' },
      ] }],
    });
    expect(entry.target).toBeUndefined();
  });
});

it('records the Gardienne redirect even if protection or defense leaves no damage to display', () => {
  const entry = journalEvent({ ...sample, allyRedirects: [{ protectedId: 'center', protectorId: 'zone' }] },
    fighters, 'Vague', 'zone');
  expect(entry.results).toEqual([{ target: 'Veilleur 2', effects: [
    { text: 'La Gardienne détourne le coup initialement destiné à Veilleur 1', tone: 'note' },
  ] }]);
});


it('attributes a Contre-garde interception to the Porteur rather than the Gardienne', () => {
  const roster = fighters.map(unit => unit.id === 'zone' ? { ...unit, name: 'Le Porteur' } : unit);
  const interception = journalEvent({ ...sample,
    allyRedirects: [{ protectedId: 'center', protectorId: 'zone', kind: 'CounterGuard' }],
    impacts: [{ combatantId: 'zone', vitalityDelta: 4, missed: false, defeated: false }],
  }, roster, 'Griffe', 'zone');
  expect(interception.results).toEqual([{ target: 'Le Porteur', effects: [
    { text: 'Le Porteur intercepte le coup destiné à Veilleur', tone: 'note' },
    { text: '−4 PV', tone: 'damage' },
  ] }]);
});

it('reports a frenzy cancellation without calling it a wound, heal or ordinary Guard absorption', () => {
  const entry = journalEvent({ ...sample, allyRedirects: [{
    protectedId: 'center', protectorId: 'zone', kind: 'CounterGuard', isDamageCancelled: true,
  }] }, fighters, 'Vague', 'zone');
  expect(entry.results).toEqual([{ target: 'Veilleur 2', effects: [
    { text: 'Frénésie : le coup destiné à Veilleur 1 est annulé', tone: 'note' },
  ] }]);
});

it('does not misrepresent temporary HP capacity changes as healing or damage', () => {
  const entry = journalEvent({ ...sample, impacts: [{
    combatantId: 'center', vitalityDelta: -25, defeated: false, missed: false,
    maxVitalityBefore: 100, maxVitalityAfter: 125, vitalityCapacityOnly: true,
    appliedEffects: [{ key: 'rempart', name: 'Dernier rempart', kind: 'StatModifier' }],
  }] }, fighters, 'Dernier rempart', 'center');
  expect(entry.results[0]?.effects).toEqual([{ text: 'Effet : Dernier rempart', tone: 'note' }]);
});

it('labels the blow that was shared while keeping the original target in the heading', () => {
  const entry = journalEvent({ ...sample, impacts: [
    { combatantId: 'center', vitalityDelta: 1, defeated: true, missed: false },
    { combatantId: 'zone', vitalityDelta: 6, defeated: false, missed: false, sharedProtectionFor: ['center'] },
  ] }, fighters, 'Frappe de bois', 'center');
  expect(entry.target).toBe('Veilleur 1');
  expect(entry.results[1]?.effects).toEqual([
    { text: 'Partage des dégâts : encaisse une part du coup destiné à Veilleur 1', tone: 'note' },
    { text: '−6 PV', tone: 'damage' },
  ]);
});

it('does not attribute the boss shield to the Gardienne', () => {
  const entry = journalEvent({ ...sample, allyRedirects: [{ protectedId: 'center', protectorId: 'zone', kind: 'BossShield' }] },
    fighters, 'Griffe', 'center');
  expect(entry.results[0]?.effects[0]?.text).toBe('Bouclier forcé : encaisse le coup à la place de Veilleur 1');
});

it('dedicates a journal line to Contre-garde expiring unused', () => {
  const entry = journalEvent({ ...sample, kind: 'Tick', actorId: 'center', counterGuardExpired: true, impacts: [] },
    fighters, '');
  expect(entry).toMatchObject({ actor: 'Veilleur 1', action: 'Contre-garde expire sans intercepter', results: [] });
});
