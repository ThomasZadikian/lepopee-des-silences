import manifest from '../../assets/combat-fx/manifest.json';
import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

// Keys are stable across ranks. Only exact, reviewed aliases may share a
// recipe. Never trim a suffix: .release, .riposte, .slow etc. have their own cues.
const keys = new Map<string,string>();
for (const { skillKey } of manifest.actions) if (skillKey) keys.set(skillKey.toLowerCase(), skillKey);
keys.set('skill.basic.strike', 'action.basic.attack');
keys.set('skill.basic.guard', 'action.basic.guard');

export function animationKey(key: string) {
  return keys.get(key.trim().toLowerCase()) ?? key;
}

export function animationEvent(event: TacticalCombatEventDto): TacticalCombatEventDto {
  if (event.kind !== 'Skill' || !event.skillKey) return event;
  const skillKey = animationKey(event.skillKey);
  return skillKey === event.skillKey ? event : { ...event, skillKey };
}
