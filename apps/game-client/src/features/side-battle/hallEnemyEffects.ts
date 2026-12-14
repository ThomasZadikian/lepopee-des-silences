import type { TacticalImpactDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';
import type { SpellFootprintTone } from './spellFootprint';

export type HallEnemySignature = 'bow-inspire' | 'bow-fear' | 'tea-restore' | 'tea-scald';

export const hallSignatureFootprint = {
  'bow-inspire': 'bloom',
  'bow-fear': 'sweep',
  'tea-restore': 'mend',
  'tea-scald': 'ember',
} satisfies Record<HallEnemySignature, SpellFootprintTone>;

// undefined: no authored variant for this technique. null: this recipient did not
// suffer an authored effect, so don't fall back to a generic impact on them.
export function hallEnemyImpact(skill: string | null | undefined, impact: TacticalImpactDto): HallEnemySignature | null | undefined {
  const dealtDamage = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
  if (skill === 'skill.hall.butler.bow-fear' && dealtDamage) return 'bow-fear';
  if (skill === 'skill.hall.butler.bow' || skill === 'skill.hall.butler.bow-fear')
    return impact.vitalityDelta < 0 || hasRecordedEffect(impact, 'hall.butler.inspired') ? 'bow-inspire' : null;
  if (skill === 'skill.hall.butler.tea') {
    if (dealtDamage) return 'tea-scald';
    return impact.vitalityDelta < 0 || hasRecordedEffect(impact, 'hall.butler.tea-physical')
      || hasRecordedEffect(impact, 'hall.butler.tea-magic') ? 'tea-restore' : null;
  }
}
