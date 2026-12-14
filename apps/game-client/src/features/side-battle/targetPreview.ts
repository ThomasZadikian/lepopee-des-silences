import type { TacticalTargetPreviewDto } from '../combat/types/combatContracts';
import type { LiveCommand } from './liveBattle';

export function targetPreviewLabel(preview: TacticalTargetPreviewDto): string {
  const effects = impactLabel(preview);
  const mana = preview.effectiveManaCost == null ? null : `${preview.effectiveManaCost} mana`;
  return mana ? `${effects} · ${mana}` : effects;
}

function impactLabel(preview: TacticalTargetPreviewDto): string {
  if (preview.kind === 'Heal') {
    return preview.amount ? `≈ +${preview.amount} PV` : '0 PV restauré';
  }
  if (preview.redirectedToName) return `Bouclier forcé · coup détourné vers ${preview.redirectedToName}`;
  const leap = preview.isLeapingStrike ? 'Bond · Exposé après l’attaque' : null;
  if (preview.effectiveness === 'Immune') return [leap, 'Immunisé'].filter(Boolean).join(' · ');
  const damage = preview.amount ? `≈ −${preview.amount} PV` : '0 PV';
  const affinity = preview.effectiveness === 'Weak' ? 'Super efficace'
    : preview.effectiveness === 'Resistant' ? 'Résistant' : null;
  const guard = preview.guardAbsorbed ? `${preview.guardAbsorbed} absorbés par la garde` : null;
  return [leap, damage, affinity, guard].filter(Boolean).join(' · ');
}

export function commandVitalityCost(command: LiveCommand, target?: string): number {
  return command.targetPreviews?.find(preview => preview.targetId === target)?.vitalitySacrifice
    ?? (command.requiresVitalityConfirmation ? command.vitalitySacrifice ?? 0 : 0);
}
