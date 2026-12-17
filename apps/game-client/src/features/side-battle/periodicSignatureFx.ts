import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { watcherBlueFireKey } from './watcherLantern';

type Variant = 'blue-fire' | 'compassion-heal' | 'compassion-burn' | 'gold-heal' | 'gold-burn';
export type PeriodicSignature = { kind: 'periodic-signature'; anchorId: string; variant: Variant; offset: number };

const signatures = new Map<string, { variant: Variant; kind: 'heal' | 'damage' }>([
  [watcherBlueFireKey, { variant: 'blue-fire', kind: 'damage' }],
  ['mane.compassion.regeneration', { variant: 'compassion-heal', kind: 'heal' }],
  ['mane.compassion.regeneration.remainder', { variant: 'compassion-heal', kind: 'heal' }],
  ['mane.compassion.burn', { variant: 'compassion-burn', kind: 'damage' }],
  ['mina.gold.heal', { variant: 'gold-heal', kind: 'heal' }],
  ['mina.gold.damage', { variant: 'gold-burn', kind: 'damage' }],
]);

/** Use only the server's actual tick, not an active icon, a translated name, or a displayed PV total. */
export function periodicSignatures(event: TacticalCombatEventDto): PeriodicSignature[] {
  if (event.kind !== 'Tick') return [];
  const byTarget = new Map<string, Set<Variant>>();
  for (const impact of event.impacts) {
    if (impact.missed || impact.dodged || impact.vitalityCapacityOnly || impact.effectiveness === 'Immune') continue;
    const signature = signatures.get(impact.periodicEffect?.effectKey ?? '');
    if (!signature) continue;
    const confirmed = signature.kind === 'heal' ? impact.vitalityDelta < 0 : impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0;
    if (!confirmed) continue;
    const variants = byTarget.get(impact.combatantId) ?? new Set<Variant>();
    variants.add(signature.variant);
    byTarget.set(impact.combatantId, variants);
  }
  return [...byTarget].flatMap(([anchorId, variants]) => [...variants].map((variant, index) => ({
    kind: 'periodic-signature', anchorId, variant,
    offset: index - (variants.size - 1) / 2,
  })));
}
