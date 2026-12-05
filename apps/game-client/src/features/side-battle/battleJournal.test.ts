import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { makeBattleFixture } from './battle.fixture';
import { journalEvent } from './battleJournal';

const sample: TacticalCombatEventDto = {
  kind: 'Skill', actorId: 'caster', actorName: 'Éclat', skillKey: 'skill', skillName: 'Vague',
  path: [], targetX: 4, targetY: 0, impacts: [], telegraphCells: null,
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
      { combatantId: 'center', x: 4, y: 0, vitalityDelta: 0, missed: false, defeated: false, effectiveness: 'Immune' },
      { combatantId: 'zone', x: 4, y: 1, vitalityDelta: 12, missed: false, defeated: false,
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
  it('attributes a periodic effect to its recorded source, not its recipient', () => {
    const entry = journalEvent({ ...sample, kind: 'Tick', actorId: 'center', impacts: [
      { combatantId: 'center', x: 4, y: 0, vitalityDelta: 5, missed: false, defeated: true,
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
