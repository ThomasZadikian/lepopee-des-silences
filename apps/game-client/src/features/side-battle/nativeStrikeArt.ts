import type { TacticalCombatEventDto } from '../combat/types/combatContracts';

const authored = ['fist', 'claw', 'sword', 'staff', 'sceptre', 'grimoire', 'magic', 'bow', 'crossbow'] as const;
export type NativeStrikeVariant = typeof authored[number];
export type NativeStrikeArt = { variant: NativeStrikeVariant; contacts: readonly string[] };

export function nativeStrikeArt(event: TacticalCombatEventDto): NativeStrikeArt | undefined {
  if (event.kind !== 'Skill') return;
  const basic = event.skillKey === 'action.basic.attack' || event.skillKey === 'skill.basic.strike';
  const firesProjectile = event.visual === 'bow' || event.visual === 'crossbow';
  if (!basic && !firesProjectile) return;
  const variant = authored.find(weapon => weapon === event.visual);
  if (!variant) return; // leaves Bond and other non-authored weapon families alone
  const contacts = event.impacts.filter(impact => impact.combatantId !== event.actorId
    && !impact.missed && !impact.dodged && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly
    && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0)).map(impact => impact.combatantId);
  return { variant, contacts: [...new Set(contacts)] };
}
