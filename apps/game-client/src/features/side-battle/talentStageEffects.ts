import { lastOathRiposteKey } from './porteurTalentEffects';
import { spellAnimationMs } from './poses';
import type { MinaDetonationDto, TacticalCombatEventDto } from '../combat/types/combatContracts';

type CastEffect = { kind: 'judgement' | 'the-world'; anchorId: string }
  | { kind: 'last-oath'; anchorId: string; rowIds: string[] };
type MinorGlyph = 'compassion-heal' | 'compassion-damage' | 'vengeance' | 'pity' | 'brotherly-love';
type ImpactEffect = { kind: 'restoration'; anchorId: string }
  | { kind: 'bomb'; anchorId: string; variant: MinaDetonationDto['kind'] }
  | { kind: 'glyph'; anchorId: string; variant: MinorGlyph };
export type TalentStageEffect = CastEffect | ImpactEffect;
export type TalentStageCue = TalentStageEffect & { id: number };

const timing = {
  'last-oath': { lead: 630, duration: 1230 },
  judgement: { lead: 730, duration: 1240 },
  'the-world': { lead: 580, duration: 1120 },
  restoration: { lead: 0, duration: 960 },
  bomb: { lead: 0, duration: 760 },
  glyph: { lead: 0, duration: 590 },
} satisfies Record<TalentStageEffect['kind'], { lead: number; duration: number }>;

export const talentStageDuration = (effect: TalentStageEffect) => spellAnimationMs(timing[effect.kind].duration);
export const talentStageLead = (effect: CastEffect) => spellAnimationMs(timing[effect.kind].lead);
export const talentStageImpactHold = (effect: ImpactEffect, motion: boolean) => motion ? talentStageDuration(effect) : 480;

export function castTalentEffect(event: TacticalCombatEventDto): CastEffect | undefined {
  if (event.kind !== 'Skill') return;
  if (event.skillKey === lastOathRiposteKey && event.targetId) return {
    kind: 'last-oath', anchorId: event.targetId,
    rowIds: [...new Set([event.targetId, ...(event.threatenedTargetIds ?? [])])],
  };
  if (event.skillKey === 'skill.mane.judgement') return { kind: 'judgement', anchorId: event.actorId };
  if (event.skillKey === 'skill.mina.the-world') return { kind: 'the-world', anchorId: event.actorId };
}

export function impactTalentEffects(event: TacticalCombatEventDto): ImpactEffect[] {
  const effects: ImpactEffect[] = [];
  const detonated = new Set<string>();
  for (const { targetId, kind } of event.minaDetonations ?? []) {
    const key = `${targetId}:${kind}`;
    if (detonated.has(key)) continue;
    detonated.add(key);
    effects.push({ kind: 'bomb', anchorId: targetId, variant: kind });
  }
  if (event.kind === 'Skill' && event.skillKey === 'skill.mina.restoration') {
    for (const impact of event.impacts) {
      // A missed/immune hit must not appear to imprison the original target.
      if (impact.appliedEffects?.some(effect => effect.key === 'mina.diamond.immobile'))
        effects.push({ kind: 'restoration', anchorId: impact.combatantId });
    }
  }
  if (event.kind === 'Skill') {
    for (const impact of event.impacts) {
      if (impact.missed || impact.dodged || impact.effectiveness === 'Immune' || impact.vitalityCapacityOnly) continue;
      const harmful = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
      const restored = impact.vitalityDelta < 0;
      const changed = Boolean(impact.appliedEffects?.length);
      let variant: MinorGlyph | undefined;
      switch (event.skillKey) {
        case 'skill.mane.compassion':
          variant = harmful ? 'compassion-damage' : restored || changed ? 'compassion-heal' : undefined;
          break;
        case 'skill.mane.vengeance': if (harmful || changed) variant = 'vengeance'; break;
        case 'skill.mane.pity': if (harmful) variant = 'pity'; break;
        case 'skill.mane.brotherly-love': if (restored || changed) variant = 'brotherly-love'; break;
      }
      if (variant) effects.push({ kind: 'glyph', anchorId: impact.combatantId, variant });
    }
  }
  return effects;
}
