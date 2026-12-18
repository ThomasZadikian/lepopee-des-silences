import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import type { BattleAnchors } from './formation';

export type PlateauVariant = 'service' | 'step' | 'revers' | 'renverse' | 'grand';
const techniques = new Map<string, PlateauVariant>([
  ['skill.hall.plateau.service', 'service'],
  ['skill.hall.plateau.step', 'step'],
  ['skill.hall.plateau.revers', 'revers'],
  ['skill.hall.plateau.renverse', 'renverse'],
  ['skill.hall.plateau.grand-service', 'grand'],
]);
export type PlateauArt = {
  variant: PlateauVariant;
  primaryId: string;
  secondaryId?: string;
  contactIds: string[];
};

// A distinct tray never rebounds onto a body that was only sharing damage.
export function plateauArtFor(event: TacticalCombatEventDto, target?: string): PlateauArt | undefined {
  if (event.kind !== 'Skill') return;
  const variant = techniques.get(event.skillKey ?? '');
  if (!variant) return;
  const primaryId = variant === 'step' ? event.actorId : event.targetId ?? target;
  if (!primaryId || (variant !== 'step' && primaryId === event.actorId)) return;
  const secondaryId = variant === 'grand'
    ? event.threatenedTargetIds?.find(id => id !== primaryId && id !== event.actorId) : undefined;
  const contactIds = [...new Set(event.impacts
    .filter(impact => (variant !== 'service' || impact.combatantId === primaryId)
      && impact.combatantId !== event.actorId && !impact.missed && !impact.dodged
      && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly
      && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0))
    .map(impact => impact.combatantId))];
  return { variant, primaryId, ...(secondaryId && { secondaryId }), contactIds };
}

type Anchor = BattleAnchors[string];
export const trayChest = (anchor: Anchor) =>
  ({ x: anchor.x * 10, y: (anchor.y * .57 + anchor.feet * .43) * 6 });
export const trayDepth = (anchor: Anchor) => Math.min(1.34, Math.max(.72, anchor.fxScale ?? 1));
export function trayFlight(source: Anchor, target: Anchor, rebound = false, shorten = false) {
  const from = trayChest(source), to = trayChest(target);
  const direction = to.x > from.x ? 1 : -1;
  const span = Math.hypot(to.x - from.x, to.y - from.y);
  const arc = Math.min(rebound ? 72 : 54, span * (rebound ? .5 : .16));
  const stops = [0, .25, .5, .75, 1].map(p => p * (shorten ? .79 : 1)).map(t => ({
    x: from.x + (to.x - from.x) * t,
    y: from.y + (to.y - from.y) * t - arc * 4 * (1 - t) * t,
  }));
  return { stops, from, to, direction };
}
