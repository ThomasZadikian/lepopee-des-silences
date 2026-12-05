import type { TacticalTargetPreviewDto } from '../combat/types/combatContracts';

export function targetPreviewLabel(preview: TacticalTargetPreviewDto): string {
  if (preview.kind === 'Heal') {
    return preview.amount ? `≈ +${preview.amount} PV` : '0 PV restauré';
  }
  if (preview.effectiveness === 'Immune') return 'Immunisé';
  const damage = preview.amount ? `≈ −${preview.amount} PV` : '0 PV';
  const affinity = preview.effectiveness === 'Weak' ? 'Super efficace'
    : preview.effectiveness === 'Resistant' ? 'Résistant' : null;
  const guard = preview.guardAbsorbed ? `${preview.guardAbsorbed} absorbés par la garde` : null;
  return [damage, affinity, guard].filter(Boolean).join(' · ');
}
