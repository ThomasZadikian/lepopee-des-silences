import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';

export const analystSkillKey = 'skill.thomas.analyst';
const erudition = 'skill.thomas.erudition';
const synthesis = 'skill.thomas.synthesis';

export type ReadingVariant = 'analyst' | 'erudition' | 'synthesis';
export const isReadingTechnique = (key: string | null) => key === analystSkillKey || key === erudition || key === synthesis;

export function readSubjects(event: TacticalCombatEventDto): { ids: string[]; variant: ReadingVariant } {
  const subjects = new Set(event.impacts.filter(impact => hasRecordedEffect(impact, 'thomas.analyzed')).map(impact => impact.combatantId));
  if (event.skillKey === synthesis) {
    // Synthèse only attempts damage against units already analyzed. Newly revealed units
    // are recorded by their mark, with no numerical damage invented by the illustration.
    for (const impact of event.impacts) {
      if (!impact.vitalityCapacityOnly && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0
        || impact.effectiveness === 'Immune' || impact.missed || impact.dodged)) subjects.add(impact.combatantId);
    }
    subjects.delete(event.actorId);
    return { ids: [...subjects], variant: 'synthesis' };
  }

  const selected = event.targetId ?? event.impacts.find(impact => hasRecordedEffect(impact, 'thomas.ally-protection'))?.combatantId;
  if (event.skillKey === erudition) {
    if (selected) subjects.add(selected);
    subjects.delete(event.actorId);
    return { ids: [...subjects], variant: 'erudition' };
  }
  const subject = selected ?? subjects.values().next().value;
  return { ids: subject && subject !== event.actorId ? [subject] : [], variant: 'analyst' };
}
