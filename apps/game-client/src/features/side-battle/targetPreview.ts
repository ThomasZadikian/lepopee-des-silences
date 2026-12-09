import type { TacticalTargetPreviewDto } from '../combat/types/combatContracts';

export function targetPreviewLabel(preview: TacticalTargetPreviewDto): string {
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
