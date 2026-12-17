import type { CombatantSkillRuntimeDto, TacticalCombatEventDto } from '../combat/types/combatContracts';
import { authoredSpellArt, type SkillImpactVariant } from './skillImpactArt';

export const spellFootprintStyle = {
  sweep: { shape: 'broken', light: '#fbe0bc', color: '#e49657' },
  ward: { shape: 'hex', light: '#fff2b1', color: '#d8a34e' },
  mend: { shape: 'petals', light: '#d7ffd3', color: '#67cc88' },
  scan: { shape: 'reticle', light: '#b3fff5', color: '#41c9d4' },
  binding: { shape: 'diamond', light: '#e6d5ff', color: '#9e71ce' },
  ember: { shape: 'broken', light: '#ffdec0', color: '#ed8b69' },
  bloom: { shape: 'petals', light: '#ffefbe', color: '#e5b74c' },
  lantern: { shape: 'hex', light: '#d2f6ff', color: '#4eaefa' },
} as const;

export type SpellFootprintTone = keyof typeof spellFootprintStyle;
export type SpellFootprintShape = typeof spellFootprintStyle[SpellFootprintTone]['shape'];

export const spellArtFootprint: Record<SkillImpactVariant, SpellFootprintTone> = {
  scan: 'scan', prism: 'binding', link: 'scan', ward: 'ward', flare: 'ember',
  bloom: 'bloom', mend: 'mend', ash: 'ember', lantern: 'lantern', tea: 'bloom',
  tray: 'sweep', binding: 'binding', wave: 'mend', bastion: 'ward', frenzy: 'ember',
};

type SkillNature = Pick<CombatantSkillRuntimeDto, 'skillType' | 'category'>;

/** Cast is a tell about the technique, never about whether the server hit. */
export function spellCastFootprint(event: TacticalCombatEventDto, nature?: SkillNature, friendly = false): SpellFootprintTone {
  const key = event.skillKey ?? '';
  if (key === 'skill.mane.judgement') return 'mend';
  if (key === 'skill.mane.compassion') return friendly ? 'mend' : 'ember';
  if (key === 'skill.mane.brotherly-love') return 'mend';
  if (key === 'skill.mina.the-world' || key === 'skill.mina.restoration') return 'binding';
  if (event.sentinelSeal || event.groundRanks?.length) return 'ward';
  const authored = authoredSpellArt(key);
  if (authored) return spellArtFootprint[authored];
  if (nature?.skillType === 'Heal') return 'mend';
  if (nature?.skillType === 'Guard' || nature?.skillType === 'Buff' || event.visual === 'guard') return 'ward';
  if (nature?.skillType === 'Debuff' || nature?.skillType === 'Status' || nature?.skillType === 'Disrupt') return 'binding';
  if (nature?.category === 'Magic' || event.visual === 'magic' || event.visual === 'grimoire') return 'ember';
  return 'sweep';
}

export function spellContactFootprint(labels: readonly { kind: string; text: string }[], base: SpellFootprintTone): SpellFootprintTone | undefined {
  if (labels.some(({ kind }) => kind === 'miss' || kind === 'dodge' || kind === 'immune')) return;
  if (labels.some(({ kind }) => kind === 'heal')) return base === 'bloom' ? 'bloom' : 'mend';
  if (labels.some(({ kind }) => kind === 'damage')) return base;
  if (labels.some(({ kind, text }) => kind === 'guard' && text.startsWith('+'))) return 'ward';
  if (labels.some(({ kind }) => kind === 'guard' || kind === 'status')) return base;
}
