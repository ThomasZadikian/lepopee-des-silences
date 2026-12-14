import type { Fighter } from './battle';
import type { BattleAnchors } from './formation';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

export const watcherLanternKey = 'skill.hall.watcher.lantern';
export const watcherBlueFireKey = 'hall.watcher.blue-fire';

export const isWatcherLanternCast = (event: TacticalCombatEventDto, target: string | undefined) =>
  event.kind === 'Skill' && event.skillKey === watcherLanternKey && !!target && target !== event.actorId;

export const hasWatcherBlueFire = (fighter: Fighter) => fighter.hp > 0
  && Boolean(fighter.periodicEffects?.some(effect => effect.key === watcherBlueFireKey
    && effect.kind === 'DamageOverTime' && (effect.ticksRemaining === null || effect.ticksRemaining > 0)));

export function projectedLanternArc(source: BattleAnchors[string], target: BattleAnchors[string]) {
  const direction = target.x >= source.x ? 1 : -1;
  const from = { x: (source.x + direction * (source.width ?? 6.5) * .27) * 10,
    y: (source.y * .57 + source.feet * .43) * 6 };
  const to = { x: (target.x - direction * (target.width ?? 6.5) * .08) * 10,
    y: (target.y * .51 + target.feet * .49) * 6 };
  const control = { x: (from.x + to.x) / 2,
    y: Math.min(from.y, to.y) - Math.min(115, Math.max(34, Math.hypot(to.x - from.x, to.y - from.y) * .225)) };
  const stops = [0, .25, .5, .75, 1].map(t => ({
    x: (1 - t) ** 2 * from.x + 2 * t * (1 - t) * control.x + t ** 2 * to.x,
    y: (1 - t) ** 2 * from.y + 2 * t * (1 - t) * control.y + t ** 2 * to.y,
  }));
  return { direction, from, stops };
}
