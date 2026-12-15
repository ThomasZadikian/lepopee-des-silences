import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { castTalentEffect, impactTalentEffects } from './talentStageEffects';

const tea: TacticalCombatEventDto = {
  kind: 'Item', skillKey: 'item.hall.butler-tea', skillName: 'Reste de thé',
  actorId: 'porteur', actorName: 'Le Porteur', targetId: 'porteur',
  impacts: [
    { combatantId: 'porteur', vitalityDelta: -18, defeated: false, missed: false },
    { combatantId: 'mina', vitalityDelta: -26, defeated: false, missed: false },
    { combatantId: 'thomas', vitalityDelta: 0, defeated: false, missed: false },
    { combatantId: 'mane', vitalityDelta: -10, defeated: true, missed: false },
  ],
};

describe('le Reste de thé en combat', () => {
  it('présente une tasse au lanceur et un retour uniquement sur les vrais soins', () => {
    expect(castTalentEffect(tea)).toEqual({ kind: 'tea-item-cast', anchorId: 'porteur' });
    expect(impactTalentEffects(tea)).toEqual([
      { kind: 'tea-item-mend', anchorId: 'porteur' },
      { kind: 'tea-item-mend', anchorId: 'mina' },
    ]);
  });

  it('joue le geste même sans variation de PV, sans inventer de soin', () => {
    const noHealthChange = { ...tea, impacts: [] };
    expect(castTalentEffect(noHealthChange)?.kind).toBe('tea-item-cast');
    expect(impactTalentEffects(noHealthChange)).toEqual([]);
  });

  it('ne détourne ni la technique du Majordome ni un autre objet', () => {
    expect(castTalentEffect({ ...tea, kind: 'Skill', skillKey: 'skill.hall.butler.tea' })).toBeUndefined();
    expect(castTalentEffect({ ...tea, skillKey: 'item.test.tonic' })).toBeUndefined();
    expect(impactTalentEffects({ ...tea, skillKey: 'item.test.tonic' })).toEqual([]);
  });
});
