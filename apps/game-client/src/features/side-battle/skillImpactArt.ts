import { watcherLanternKey } from './watcherLantern';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

// A small vocabulary of readable gestures; the resolver still decides what actually lands.
export const skillImpactArt = {
  scan: { light: '#b3fff5', hue: '#41c9d4', sweep: 'M-56 17h112M-40-26h-10v12M40-26h10v12M-40 29h-10v-12M40 29h10v-12M-26 13l9-10 10 5 15-15 17 10', rise: false },
  prism: { light: '#f0d7ff', hue: '#9e82ed', sweep: 'M0-47 41 18 0 42-41 18ZM0-47v89m-41-24 82 0M-22-12h44', rise: false },
  link: { light: '#c4ffea', hue: '#56c9ad', sweep: 'M-10-25-28-25-44-8v13l14 14h18l15-14M10 25h18L44 8V-5L30-19H12L-3-5m-13 18 33-27', rise: false },
  ward: { light: '#fff2b1', hue: '#d8a34e', sweep: 'M0-47 39-30v26Q35 25 0 42-35 25-39-4v-26ZM0-37 28-23v20Q26 18 0 30-26 18-28-3v-20ZM-16-2l10 11 23-22', rise: true },
  flare: { light: '#fff6b8', hue: '#f09567', sweep: 'M-50 30-31-8-20 1-3-42 7-11 34-32 31-4 55-4 37 15', rise: false },
  bloom: { light: '#ffefbe', hue: '#e5b74c', sweep: 'M-38 35Q-5 20 1-32M-9 12Q-44 12-45-11Q-19-14-9 12M-1-2Q15-36 45-27Q42-5-1-2M6-25Q-5-48 18-53Q33-38 6-25', rise: true },
  mend: { light: '#d7ffd3', hue: '#67cc88', sweep: 'M-42 29Q-47 6-21-5M-50 2Q-53-27-25-34M0-30V22m-26-26h52M25 29Q58 13 47-8', rise: true },
  ash: { light: '#ffdec0', hue: '#ed8b69', sweep: 'M-48 30Q-25 16-21-5Q-11 3-9 12Q8-13 2-38Q26-21 27 1Q36-8 43-13Q55 13 35 31', rise: true },
  lantern: { light: '#d2f6ff', hue: '#4eaefa', sweep: 'M-18 25h36l8-40-26-18-26 18ZM-12-29Q-15-51 0-51T12-29M-4 16q17-13 5-24-10 13-5 24', rise: true },
  tea: { light: '#fff3d4', hue: '#bd8d61', sweep: 'M-28 3H20L14 25H-17ZM20 5H30Q47 11 27 19H17M-36 30H30M-17-7Q-34-21-14-32M0-9Q13-21-2-29T0-49M16-9Q33-23 16-38', rise: true },
  tray: { light: '#fff3d4', hue: '#dda45e', sweep: 'M-38-11Q0-24 38-11Q56 0 33 8Q0 21-33 8Q-56 0-38-11ZM-58-9h16m-21 12h16m-5 13h16', rise: false },
  binding: { light: '#e6d5ff', hue: '#9e71ce', sweep: 'M-34-29-47-10v19l14 18m67-56 13 19v19L33 27M-22-32 23 25m-46 0 47-59M0-47v9m0 70v9', rise: false },
  bastion: { light: '#fff2cb', hue: '#c19c52', sweep: 'M0-57 43-34 40 22Q27 46 0 54-27 46-40 22L-43-34Z', rise: true },
  frenzy: { light: '#ffc09b', hue: '#ea7060', sweep: 'M-42 18Q-36-9-24-15M-34 28Q-20 1-13-8M-10 33Q4 15 7-14M10 31Q32 17 36-9', rise: true },
  wave: { light: '#e3ffe2', hue: '#76d5ae', sweep: 'M-48 14Q-21-14 3 12T48 13M-51-4Q-24-32 3-8T49-6M-32 32Q-9 14 12 30', rise: false },
} as const;
export type SkillImpactVariant = keyof typeof skillImpactArt;

const authored = new Map<string, SkillImpactVariant>([
  ['skill.thomas.erudition', 'scan'], ['skill.thomas.synthesis', 'scan'],
  ['skill.thomas.alteration', 'prism'], ['skill.thomas.mutual-link', 'link'], ['skill.thomas.mutual-strike', 'link'],
  ['skill.thomas.tactical-alert', 'ward'], ['skill.porteur.last-oath', 'ward'],
  ['skill.porteur.counter-guard', 'ward'], ['skill.porteur.dernier-rempart', 'bastion'], ['skill.porteur.frenesie', 'frenzy'],
  ['skill.mina.gold-experience', 'bloom'], ['skill.mina.miniature', 'binding'],
  ['skill.hall.watcher.ward', 'ward'], ['skill.hall.watcher.sight', 'scan'],
  ['skill.hall.watcher.inquisition', 'prism'], ['skill.hall.watcher.vigil', 'flare'], ['skill.hall.watcher.lantern', 'lantern'],
  ['skill.hall.sentinel.assise', 'ward'], ['skill.hall.sentinel.wave', 'wave'], ['skill.hall.sentinel.lintel', 'flare'],
  ['skill.hall.butler.bow', 'bloom'], ['skill.hall.butler.bow-fear', 'wave'], ['skill.hall.butler.tea', 'tea'],
  ...['grand-service', 'renverse', 'revers', 'service', 'step'].map(key =>
    [`skill.hall.plateau.${key}`, 'tray'] as const),
]);

export const authoredSpellArt = (key: string) => authored.get(key);

// These moves already have purpose-built choreography, ground decals or apparatus.
const stagedSeparately = new Set([
  'action.basic.attack', 'action.basic.guard', 'skill.basic.strike', 'skill.basic.guard',
  watcherLanternKey, 'skill.thomas.analyst', 'skill.mina.restoration', 'skill.mina.stand-proud', 'skill.hall.sentinel.seal', 'skill.hall.sentinel.seal.release',
  'skill.hall.sentinel.gate', 'skill.hall.sentinel.gate.release', 'skill.hall.butler.call', 'skill.porteur.last-oath.riposte',
  'skill.porteur.rafale', 'skill.porteur.counter-guard.riposte', 'skill.porteur.counter-guard.second-riposte',
  'skill.porteur.counter-guard.delayed-riposte',
]);
export function skillArtForImpact(event: TacticalCombatEventDto, impact: TacticalImpactDto): SkillImpactVariant | undefined {
  const skill = event.skillKey;
  if (!skill || stagedSeparately.has(skill)
    || ['flurry', 'spin-hit', 'spin-last', 'riposte'].some(motion => motion === event.visual)) return;
  const damage = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
  const heal = impact.vitalityDelta < 0;
  const guard = (impact.guardGranted ?? 0) > 0;
  const applied = impact.appliedEffects ?? [];
  if (!damage && !heal && !guard && applied.length === 0) return;
  if (skill === 'skill.mina.the-world') return 'binding';
  if (skill === 'skill.mane.judgement') return heal ? 'mend' : damage ? 'wave' : undefined;
  if (skill === 'skill.hall.butler.bow-fear' && !damage) return 'bloom';
  if (authored.has(skill)) return authored.get(skill);
  if (heal) return 'mend';
  if (guard) return 'ward';
  if (applied.some(effect => effect.kind === 'Debuff')) return 'binding';
  if (applied.length > 0 && !damage) return 'ward';
  if (damage && (event.visual === 'magic' || event.visual === 'staff' || event.visual === 'grimoire')) return 'flare';
}
