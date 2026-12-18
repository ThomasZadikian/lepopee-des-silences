import type { TacticalImpactDto } from '../combat/types/combatContracts';

export type WatcherSignature = 'ward' | 'ward-mirror' | 'inquisition' | 'sentence' | 'sight' | 'vigil' | 'grace';

export function gainedWatcherMark(impact: TacticalImpactDto, key: string) {
  if (impact.appliedEffects?.some(effect => effect.key === key)) return true;
  const before = impact.nonVitalityEffectsBefore?.find(effect => effect.key === key);
  const after = impact.nonVitalityEffectsAfter?.find(effect => effect.key === key);
  return !!after && (!before || after.magnitude > before.magnitude);
}

// null skips the generic impact glyph for a recognized spell with no visual result.
export function watcherSpellImpact(skill: string | null | undefined, impact: TacticalImpactDto): WatcherSignature | null | undefined {
  switch (skill) {
    case 'skill.hall.watcher.ward':
      return gainedWatcherMark(impact, 'hall.watcher.ward')
        ? gainedWatcherMark(impact, 'hall.watcher.mirror') ? 'ward-mirror' : 'ward'
        : null;
    case 'skill.hall.watcher.inquisition':
      if (impact.vitalityDelta <= 0 && (impact.guardAbsorbed ?? 0) <= 0) return null;
      return gainedWatcherMark(impact, 'hall.watcher.sentence') ? 'sentence' : 'inquisition';
    case 'skill.hall.watcher.sight':
      return gainedWatcherMark(impact, 'hall.watcher.sight') ? 'sight' : null;
    case 'skill.hall.watcher.vigil':
      return gainedWatcherMark(impact, 'hall.watcher.vigil') ? 'vigil' : null;
  }
}
