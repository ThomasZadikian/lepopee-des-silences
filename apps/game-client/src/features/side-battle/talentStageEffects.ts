import { hallReactionEffects, type HallReactionEffect } from './hallReactionEffects';
import { periodicSignatures, type PeriodicSignature } from './periodicSignatureFx';
import { skillArtForImpact, type SkillImpactVariant } from './skillImpactArt';
import { guardResolveEffectKey, lastOathRiposteKey } from './porteurTalentEffects';
import { spellAnimationMs } from './poses';
import type { MinaDetonationDto, SideCombatRank, TacticalCombatEventDto } from '../combat/types/combatContracts';

import { gainedWatcherMark, watcherSpellImpact, type WatcherSignature } from './watcherSignatureEffects';
import { hallEnemyImpact, type HallEnemySignature } from './hallEnemyEffects';
import { hasRecordedEffect } from './battleImpactPresentation';
import type { GuardSignatureCue } from './guardSignature';
import { butlerArrival, tacticalSupportImpact, type SupportSignature } from './supportSignatures';
import { isReadingTechnique, readSubjects, type ReadingVariant } from './thomasReading';
import { thomasTechniqueEffects, type ThomasTechniqueEffect } from './thomasTechniqueEffects';
import { trainingSpellImpact, type TrainingSignature } from './trainingSignatures';
import { minaEchoSkillKey, minaGoldSkillKey, minaSignatureImpact, type MinaSignatureVariant } from './minaSignatureImpact';

import { reflectionEffects, type ReflectionEffect } from './reflectionEffects';

const teaItemKey = 'item.hall.butler-tea';

type SentinelWindup = { kind: 'sentinel-windup'; variant: 'wave' | 'lintel'; anchorId: string; sourceId: string; contacted: boolean };
type CastEffect = SentinelWindup | { kind: 'judgement' | 'the-world' | 'tea-item-cast'; anchorId: string }
  | { kind: 'last-oath'; anchorId: string; rowIds: string[] };
type MinorGlyph = 'compassion-heal' | 'compassion-damage';
type ManeSignatureVariant = 'vengeance-armed' | 'vengeance-retaliation' | 'pity' | 'brotherly-love';
export const heroicGlyphs = {
  HeroicMobile: { color: '#f5cb92', label: 'Garde mobile', path: 'M-34 7Q-7-7 32-3M-34 15Q-2 0 29 4M17-12 33-4 19 6' },
  HeroicLastBreath: { color: '#ffc297', label: 'Sauvé à 1 PV', path: 'M0-24 19-16v14Q18 15 0 22-18 15-19-2v-14ZM2-20-4-7 5-2-2 9 2 17' },
  HeroicReprise: { color: '#9cf6df', label: 'Reprise', path: 'M-31-9Q-14-23 0 0M-22 10Q-15-2 0 0M0-18 13-11v8Q12 10 0 17-11 10-13-3v-8Z' },
  HeroicLanding: { color: '#faffc4', label: 'Atterrissage stable', path: 'M0-21v24m-10-12L0 3 10-9M-21 7 0 12 21 7M-27 14 0 20 27 14' },
  HeroicFlurry: { color: '#ffbc87', label: 'Garde brisée', path: 'M-21-19-7-4-20 1-10 15M10-20 5-3 19-8 12 13M-7 4 5 15M13-1 27 1' },
  HeroicAnchor: { color: '#e8b3fb', label: 'Ancrage', path: 'M0-20v37m-10-24h20m-26 3v11l16 10 16-10v-11M-22 19h44' },
  HeroicSecondWind: { color: '#fdd687', label: 'Frénésie +1 tour', path: 'M-13 12A18 18 0 1 1 16 6m-2-10 3 11 10-6M0-11v19m-9-9H9' },
  HeroicWave: { color: '#ffb57d', label: 'Repoussé', path: 'M-28 15Q-6-4 24 6M-27 3-11-9 4 2m4-8 12-10 13 13' },
  HeroicKeptOath: { color: '#fceab0', label: 'Serment intact', path: 'M-29 1Q-16 17-2 0m-9-12 7-5-3 10M-2 0 20-19l4 4L3 5M-10 4l13 11' },
  HeroicUnyielding: { color: '#fff2b5', label: 'Le rang ne cède pas', path: 'M0-18 13-11v8Q12 10 0 17-12 10-13-3v-8ZM-31-3q8-11 15-5m32 0q7-6 15 5M-27 12l9-4m36 0 9 4' },
} as const;
type HeroicGlyph = keyof typeof heroicGlyphs;

type ImpactEffect = { kind: 'heroic-accent'; anchorId: string; variant: HeroicGlyph; sourceId?: string; previousRank?: SideCombatRank }
  | { kind: 'tea-item-mend'; anchorId: string }
  | ReflectionEffect
  | GuardSignatureCue
  | PeriodicSignature
  | HallReactionEffect
  | { kind: 'oath-contact'; anchorId: string }
  | ThomasTechniqueEffect
  | { kind: 'analyst-reading'; anchorId: string; readerId: string; variant?: ReadingVariant }
  | { kind: 'support-signature'; anchorId: string; variant: SupportSignature; sourceId?: string }
  | { kind: 'watcher-signature'; anchorId: string; variant: WatcherSignature; sourceId?: string }
  | { kind: 'training-signature'; anchorId: string; variant: TrainingSignature }
  | { kind: 'hall-signature'; anchorId: string; variant: HallEnemySignature; sourceId?: string }
  | { kind: 'mane-signature'; anchorId: string; variant: ManeSignatureVariant }
  | { kind: 'mina-signature'; anchorId: string; variant: MinaSignatureVariant }
  | { kind: 'restoration'; anchorId: string }
  | { kind: 'bomb'; anchorId: string; variant: MinaDetonationDto['kind'] }
  | { kind: 'glyph'; anchorId: string; variant: MinorGlyph }
  | { kind: 'skill-art'; anchorId: string; variant: SkillImpactVariant; sourceId?: string };
export type TalentStageEffect = CastEffect | ImpactEffect;
export type TalentStageCue = TalentStageEffect & { id: number };

const timing = {
  'watcher-pull': { lead: 0, duration: 540 },
  'butler-entourage': { lead: 0, duration: 630 },
  'periodic-signature': { lead: 0, duration: 540 },
  'sentinel-windup': { lead: 675, duration: 970 },
  'last-oath': { lead: 750, duration: 1430 },
  'tea-item-cast': { lead: 480, duration: 850 },
  'tea-item-mend': { lead: 0, duration: 670 },
  judgement: { lead: 820, duration: 1450 },
  'the-world': { lead: 780, duration: 1480 },
  'analyst-reading': { lead: 0, duration: 1100 },
  'thomas-signature': { lead: 0, duration: 730 },
  'reflection-signature': { lead: 0, duration: 610 },
  'guard-signature': { lead: 0, duration: 415 },
  'oath-contact': { lead: 0, duration: 550 },
  'watcher-signature': { lead: 0, duration: 730 },
  'support-signature': { lead: 0, duration: 730 },
  'training-signature': { lead: 0, duration: 690 },
  'hall-signature': { lead: 0, duration: 730 },
  'mane-signature': { lead: 0, duration: 1010 },
  'mina-signature': { lead: 0, duration: 1000 },
  restoration: { lead: 0, duration: 1110 },
  bomb: { lead: 0, duration: 890 },
  glyph: { lead: 0, duration: 720 },
  'skill-art': { lead: 0, duration: 730 },
  'heroic-accent': { lead: 0, duration: 570 },
} satisfies Record<TalentStageEffect['kind'], { lead: number; duration: number }>;

// Stretch the animated cast alongside its lead. Keep existing reading windows on
// repeated impacts so a four-person buff does not add four pauses.
export const talentStageDuration = (effect: TalentStageEffect) => {
  const { lead, duration } = timing[effect.kind];
  return lead ? spellAnimationMs(duration) : Math.round(duration * 1.3);
};
export const talentStageLead = (effect: CastEffect) => spellAnimationMs(timing[effect.kind].lead);
export const talentStageImpactHold = (effect: ImpactEffect, motion: boolean) => effect.kind === 'guard-signature' || effect.kind === 'oath-contact' ? 0 : motion ? talentStageDuration(effect) : 480;

export function castTalentEffect(event: TacticalCombatEventDto): CastEffect | undefined {
  if (event.kind === 'Item' && event.skillKey === teaItemKey) return { kind: 'tea-item-cast', anchorId: event.actorId };
  if (event.kind !== 'Skill') return;
  if (event.skillKey === 'skill.hall.sentinel.wave' || event.skillKey === 'skill.hall.sentinel.lintel') {
    const target = event.targetId ?? event.threatenedTargetIds?.[0]
      ?? event.impacts.find(impact => impact.combatantId !== event.actorId)?.combatantId;
    if (target && target !== event.actorId) {
      const contacted = event.impacts.some(impact => impact.combatantId === target && !impact.missed
        && !impact.dodged && !impact.vitalityCapacityOnly && impact.effectiveness !== 'Immune'
        && !!hallEnemyImpact(event.skillKey, impact));
      return { kind: 'sentinel-windup', variant: event.skillKey.endsWith('.wave') ? 'wave' : 'lintel',
        anchorId: target, sourceId: event.actorId, contacted };
    }
  }
  if (event.skillKey === lastOathRiposteKey && event.targetId) return {
    kind: 'last-oath', anchorId: event.targetId,
    rowIds: [...new Set([event.targetId, ...(event.threatenedTargetIds ?? [])])],
  };
  if (event.skillKey === 'skill.mane.judgement') return { kind: 'judgement', anchorId: event.actorId };
  if (event.skillKey === 'skill.mina.the-world') return { kind: 'the-world', anchorId: event.actorId };
}

export function impactTalentEffects(event: TacticalCombatEventDto): ImpactEffect[] {
  if (event.kind === 'Item' && event.skillKey === teaItemKey) return event.impacts
    .filter(impact => impact.vitalityDelta < 0 && !impact.vitalityCapacityOnly
      && !impact.defeated && !impact.missed && !impact.dodged && impact.effectiveness !== 'Immune')
    .map(impact => ({ kind: 'tea-item-mend', anchorId: impact.combatantId }));
  const effects: ImpactEffect[] = [...periodicSignatures(event), ...hallReactionEffects(event), ...reflectionEffects(event)];
  const arrived = butlerArrival(event);
  if (arrived) effects.push({ kind: 'support-signature', anchorId: arrived, variant: 'arrival', sourceId: event.actorId });
  for (const cue of event.heroicCues ?? []) {
    if (Object.hasOwn(heroicGlyphs, cue.key))
      effects.push({ kind: 'heroic-accent', anchorId: cue.targetId, variant: cue.key as HeroicGlyph,
        ...(cue.key === 'HeroicUnyielding' && event.targetId ? { sourceId: event.targetId } : {}),
        ...(cue.key === 'HeroicMobile' && event.previousRank ? { previousRank: event.previousRank } : {}) });
  }
  for (const impact of event.impacts) {
    if (!impact.defeated && gainedWatcherMark(impact, 'hall.watcher.grace'))
      effects.push({ kind: 'watcher-signature', anchorId: impact.combatantId, variant: 'grace' });
    const before = impact.nonVitalityEffectsBefore ?? [];
    const after = impact.nonVitalityEffectsAfter ?? [];
    if (!before.some(effect => effect.key === 'porteur.heroic.anchored')
      && after.some(effect => effect.key === 'porteur.heroic.anchored'))
      effects.push({ kind: 'heroic-accent', anchorId: impact.combatantId, variant: 'HeroicAnchor' });
    const elan = (list: typeof before) => list.find(effect => effect.key === guardResolveEffectKey)?.magnitude ?? 0;
    if (event.counterGuardExpired && elan(after) - elan(before) === 10)
      effects.push({ kind: 'heroic-accent', anchorId: impact.combatantId, variant: 'HeroicKeptOath' });
  }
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
  // The actual reaction records the spent status on Mané and a second impact
  // on the attacker. Arming alone, or a hit shielded from damage, cannot launch it.
  const recoil = event.impacts.find(impact => impact.combatantId === event.actorId && !impact.vitalityCapacityOnly
    && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0));
  const retaliation = event.kind === 'Skill' && recoil && event.impacts.some(impact =>
    impact.combatantId !== event.actorId && impact.appliedEffects?.some(effect => effect.key === 'mane.vengeance.spent'));
  if (retaliation) effects.push({ kind: 'mane-signature', anchorId: recoil.combatantId, variant: 'vengeance-retaliation' });
  if (event.kind === 'Skill' && isReadingTechnique(event.skillKey)) {
    const { ids, variant } = readSubjects(event);
    for (const anchorId of ids)
      effects.push({ kind: 'analyst-reading', anchorId, readerId: event.actorId, ...(variant !== 'analyst' && { variant }) });
    return effects;
  }
  const thomas = thomasTechniqueEffects(event);
  if (thomas) return [...effects, ...thomas];
  if (event.kind === 'Skill') {
    for (const impact of event.impacts) {
      // The originator's loss is a resolved counter from elsewhere, not a second contact by this skill.
      if (impact.combatantId === event.actorId && impact.reflectionCues?.some(cue => cue.phase === 'return')) continue;
      if (impact.missed || impact.dodged || impact.effectiveness === 'Immune' || impact.vitalityCapacityOnly) continue;
      const harmful = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
      if (event.skillKey === lastOathRiposteKey) {
        if (harmful) effects.push({ kind: 'oath-contact', anchorId: impact.combatantId });
        continue;
      }
      const restored = impact.vitalityDelta < 0;
      const changed = Boolean(impact.appliedEffects?.length);
      if (event.skillKey === minaEchoSkillKey || event.skillKey === minaGoldSkillKey) {
        const mina = minaSignatureImpact(event, impact);
        if (mina) effects.push({ kind: 'mina-signature', anchorId: impact.combatantId, variant: mina });
        continue;
      }
      if (event.skillKey === 'skill.mane.vengeance' && hasRecordedEffect(impact, 'mane.vengeance.armed')) {
        effects.push({ kind: 'mane-signature', anchorId: impact.combatantId, variant: 'vengeance-armed' });
        continue;
      }
      if (event.skillKey === 'skill.mane.pity' && harmful) {
        effects.push({ kind: 'mane-signature', anchorId: impact.combatantId, variant: 'pity' });
        continue;
      }
      if (event.skillKey === 'skill.mane.brotherly-love'
        && (restored || hasRecordedEffect(impact, 'mane.brotherly-love.guard'))) {
        effects.push({ kind: 'mane-signature', anchorId: impact.combatantId, variant: 'brotherly-love' });
        continue;
      }

      const watcher = watcherSpellImpact(event.skillKey, impact);
      if (watcher !== undefined) {
        if (watcher) effects.push({ kind: 'watcher-signature', anchorId: impact.combatantId, variant: watcher,
          ...((watcher === 'ward' || watcher === 'ward-mirror' || watcher === 'sight')
            && event.actorId !== impact.combatantId ? { sourceId: event.actorId } : {}) });
        continue;
      }

      const support = tacticalSupportImpact(event.skillKey, impact);
      if (support !== undefined) {
        if (support) effects.push({ kind: 'support-signature', anchorId: impact.combatantId, variant: support,
          ...(event.actorId !== impact.combatantId ? { sourceId: event.actorId } : {}) });
        continue;
      }

      const training = trainingSpellImpact(event, impact);
      if (training !== undefined) {
        if (training) effects.push({ kind: 'training-signature', anchorId: impact.combatantId, variant: training });
        continue;
      }

      const hallEnemy = hallEnemyImpact(event.skillKey, impact);
      if (hallEnemy !== undefined) {
        if (hallEnemy) effects.push({ kind: 'hall-signature', anchorId: impact.combatantId, variant: hallEnemy,
          ...(event.actorId !== impact.combatantId ? { sourceId: event.actorId } : {}) });
        continue;
      }

      let variant: MinorGlyph | undefined;
      switch (event.skillKey) {
        case 'skill.mane.compassion':
          variant = harmful ? 'compassion-damage' : restored || changed ? 'compassion-heal' : undefined;
          break;
      }
      if (variant) {
        effects.push({ kind: 'glyph', anchorId: impact.combatantId, variant });
      } else {
        const art = skillArtForImpact(event, impact);
        if (art) effects.push({ kind: 'skill-art', anchorId: impact.combatantId, variant: art,
          ...(art === 'link' && event.actorId !== impact.combatantId ? { sourceId: event.actorId } : {}) });
      }
    }
  }
  return effects;
}
