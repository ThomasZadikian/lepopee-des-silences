import type { Fighter } from './battle';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

export const watcherLanternKey = 'skill.hall.watcher.lantern';
export const watcherBlueFireKey = 'hall.watcher.blue-fire';

export const isWatcherLanternCast = (event: TacticalCombatEventDto, target: string | undefined) =>
  event.kind === 'Skill' && event.skillKey === watcherLanternKey && !!target && target !== event.actorId;

export const hasWatcherBlueFire = (fighter: Fighter) => fighter.hp > 0
  && Boolean(fighter.periodicEffects?.some(effect => effect.key === watcherBlueFireKey
    && effect.kind === 'DamageOverTime' && (effect.ticksRemaining === null || effect.ticksRemaining > 0)));
