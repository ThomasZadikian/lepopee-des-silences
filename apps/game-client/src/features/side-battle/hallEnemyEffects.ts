import type { TacticalImpactDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';
import type { SpellFootprintTone } from './spellFootprint';

export type SentinelSignature = 'sentinel-assise' | 'sentinel-wave' | 'sentinel-lintel';
export type HallEnemySignature = 'bow-inspire' | 'bow-fear' | 'tea-restore' | 'tea-scald' | SentinelSignature;

export const isSentinelSignature = (variant: HallEnemySignature): variant is SentinelSignature =>
  variant === 'sentinel-assise' || variant === 'sentinel-wave' || variant === 'sentinel-lintel';

export const hallSignatureFootprint = {
  'bow-inspire': 'bloom',
  'bow-fear': 'sweep',
  'tea-restore': 'mend',
  'tea-scald': 'ember',
  'sentinel-assise': 'ward',
  'sentinel-wave': 'sweep',
  'sentinel-lintel': 'ember',
} satisfies Record<HallEnemySignature, SpellFootprintTone>;

// undefined: no authored variant for this technique. null: this recipient did not
// suffer an authored effect, so don't fall back to a generic impact on them.
export function hallEnemyImpact(skill: string | null | undefined, impact: TacticalImpactDto): HallEnemySignature | null | undefined {
  const dealtDamage = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
  if (skill === 'skill.hall.sentinel.assise') return (impact.guardGranted ?? 0) > 0 ? 'sentinel-assise' : null;
  if (skill === 'skill.hall.sentinel.wave') return dealtDamage || hasRecordedEffect(impact, 'hall.sentinel.slow')
    ? 'sentinel-wave' : null;
  if (skill === 'skill.hall.sentinel.lintel') return dealtDamage ? 'sentinel-lintel' : null;
  if (skill === 'skill.hall.butler.bow-fear' && dealtDamage) return 'bow-fear';
  if (skill === 'skill.hall.butler.bow' || skill === 'skill.hall.butler.bow-fear')
    return impact.vitalityDelta < 0 || hasRecordedEffect(impact, 'hall.butler.inspired') ? 'bow-inspire' : null;
  if (skill === 'skill.hall.butler.tea') {
    if (dealtDamage) return 'tea-scald';
    return impact.vitalityDelta < 0 || hasRecordedEffect(impact, 'hall.butler.tea-physical')
      || hasRecordedEffect(impact, 'hall.butler.tea-magic') ? 'tea-restore' : null;
  }
}
