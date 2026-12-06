import { describe, expect, it } from 'vitest';
import type { CombatantStatusEffectDto, TacticalCombatEventDto, TacticalCombatRuntimeDto } from '../combat/types/combatContracts';
import { openingSnapshot, settleEvent } from './liveBattle';

const effect: CombatantStatusEffectDto = {
  key: 'poison', displayName: 'Poison', kind: 'DamageOverTime', stat: 'None', magnitude: 4,
  stacks: 1, perTickAmount: 4, signedPerTickAmount: -4, isMagnitudePercentOfBaseStat: false,
  ticksRemaining: 2, isPermanent: false, tickIntervalTurns: 1,
};
const state: TacticalCombatRuntimeDto = {
  id: 'ongoing', status: 'Active', roundNumber: 1, activeCombatantId: 'target', initiativeOrder: ['target'],
  allies: [], enemies: [{
    rank: 'front', slot: 0, hasActed: false, skillCooldowns: {},
    combatant: {
      id: 'target', sourceKey: 'fixture', displayName: 'Sentinelle', side: 'Enemy', archetype: 'fixture',
      maxVitality: 20, currentVitality: 20, guard: 0, mana: 10, maxMana: 10, charge: 0, status: 'Active',
      naturalEmotionalRegister: 'Peur', effectiveAttackRegister: 'Silence', skills: [],
      incomingAffinities: [], statusEffects: [effect, { ...effect, kind: 'StatModifier', key: 'attack-up' }],
    },
  }],
  riskTier: 'Calme', usableBattleItems: [], usedOnceSkillKeys: [], canFlee: false,
};
const tick: TacticalCombatEventDto = {
  kind: 'Tick', actorId: 'target', actorName: 'Sentinelle', skillKey: null, skillName: null, impacts: [{
    combatantId: 'target', vitalityDelta: 0, defeated: false, missed: false, periodicEffectsAfter: [],
  }],
};

describe('status effects during live combat playback', () => {
  it('hydrates only periodic effects and uses the effective attack register', () => {
    const normal = openingSnapshot({ before: state, after: state, events: [] });
    expect(normal.fighters[0]).toMatchObject({ attackRegister: 'Silence', periodicEffects: [effect] });
  });

  it('clears the last periodic badge on a status-only impact', () => {
    const before = openingSnapshot({ before: state, after: state, events: [] });
    expect(settleEvent(before, tick, state).fighters[0]?.periodicEffects).toEqual([]);
  });

  it('does not show a new effect ahead of the event on the opening animation', () => {
    const incoming: TacticalCombatEventDto = {
      ...tick, kind: 'Skill', impacts: [{
        ...tick.impacts[0]!, appliedEffects: [{ key: effect.key, name: effect.displayName, kind: effect.kind }],
        periodicEffectsAfter: [effect],
      }],
    };
    const before = openingSnapshot({ before: null, after: state, events: [incoming] });
    expect(before.fighters[0]?.periodicEffects).toEqual([]);
    expect(settleEvent(before, incoming, state).fighters[0]?.periodicEffects).toEqual([effect]);
  });
  it('replays a buff at its application then expires it without losing a periodic effect', () => {
    const buff: CombatantStatusEffectDto = {
      ...effect, key: 'atk+', displayName: 'Élan', kind: 'StatModifier', stat: 'AttackPower', magnitude: 3,
    };
    const without = openingSnapshot({ before: state, after: state, events: [] });
    const applied = settleEvent(without, {
      ...tick, kind: 'Skill', impacts: [{
        ...tick.impacts[0]!, periodicEffectsAfter: undefined, nonVitalityEffectsBefore: [], nonVitalityEffectsAfter: [buff],
      }],
    }, state);
    expect(applied.fighters[0]?.otherEffects).toEqual([buff]);
    expect(applied.fighters[0]?.periodicEffects).toEqual([effect]);
    const expired = settleEvent(applied, { ...tick, impacts: [{
      ...tick.impacts[0]!, periodicEffectsAfter: undefined, nonVitalityEffectsAfter: [],
    }] }, state);
    expect(expired.fighters[0]?.otherEffects).toEqual([]);
    expect(expired.fighters[0]?.periodicEffects).toEqual([effect]);
  });

});
