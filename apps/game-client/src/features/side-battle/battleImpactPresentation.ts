import type { TacticalImpactDto } from '../combat/types/combatContracts';

// The pending seal already has its own floor telegraph; actual buffs and debuffs stay visible.
export const sentinelPendingEffectKey = 'hall.sentinel.seal.pending';
export const criticalHitLabel = 'Coup critique';
export const impactAffinityLabels = { Weak: 'Super efficace', Resistant: 'Peu efficace' } as const;

export type ImpactQuality = {
  critical: boolean;
  affinity?: keyof typeof impactAffinityLabels;
};

export type ImpactKind = 'damage' | 'heal' | 'guard' | 'miss' | 'dodge' | 'immune' | 'status';
export type ImpactLabel = { kind: ImpactKind; text: string };
export type ImpactFeedback = { targetId: string; labels: ImpactLabel[]; quality?: ImpactQuality };

export function hitQuality(impact: TacticalImpactDto): ImpactQuality | undefined {
  if (impact.missed || impact.dodged || impact.effectiveness === 'Immune'
    || !((impact.guardAbsorbed ?? 0) > 0 || (!impact.vitalityCapacityOnly && impact.vitalityDelta > 0))) return;
  const affinity = impact.effectiveness ?? undefined;
  if (affinity || impact.critical) return { affinity, critical: impact.critical === true };
}

export function hasRecordedEffect(impact: TacticalImpactDto, key: string) {
  return impact.appliedEffects?.some(effect => effect.key === key)
    || impact.nonVitalityEffectsAfter?.some(effect => effect.key === key)
    || impact.periodicEffectsAfter?.some(effect => effect.key === key) || false;
}
