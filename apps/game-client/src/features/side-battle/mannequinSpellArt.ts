import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';

export type MannequinSpellArt = {
  variant: 'wood-strike' | 'wood-sweep' | 'rotation' | 'rotation-slow';
  beat: 0 | 1 | 2;
  contacts: ReadonlyArray<string>;
};

export function mannequinSpellArt(event: TacticalCombatEventDto): MannequinSpellArt | undefined {
  if (event.kind !== 'Skill') return;
  const variant = event.skillKey === 'skill.training.boss.strike' ? 'wood-strike'
    : event.skillKey === 'skill.training.boss.sweep' ? 'wood-sweep'
    : event.skillKey === 'skill.training.boss.rotation' ? 'rotation'
    : event.skillKey === 'skill.training.boss.rotation.slow' ? 'rotation-slow' : undefined;
  if (!variant) return;
  // The boss may stop after one or two strikes. Never infer a third from the skill name.
  const beat = variant === 'rotation' ? event.visual === 'spin-last' ? 2 : event.visual === 'spin-hit' ? 1 : 0 : 0;
  const contacts = event.impacts.filter(impact => impact.combatantId !== event.actorId
    && !impact.missed && !impact.dodged && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly
    && (variant === 'rotation-slow' ? hasRecordedEffect(impact, 'training.boss.rotation.slow')
      : impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0)).map(impact => impact.combatantId);
  return { variant, beat, contacts: [...new Set(contacts)] };
}
