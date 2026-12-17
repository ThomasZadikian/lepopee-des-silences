import type { RunItemOrigin } from '../../features/runs/types/runTypes';

const labels: Record<RunItemOrigin['kind'], string> = {
  Combat: 'Butin de combat',
  GroundLoot: 'Butin au sol',
  Merchant: 'Marchand',
  Exploration: 'Trouvé en exploration',
  Gift: 'Don',
  DevTools: 'Outils de développement',
  Mixed: 'Provenances multiples',
  Starter: 'Équipement de départ',
};

export function itemOriginLabel(origin?: RunItemOrigin | null): string {
  if (!origin || !Object.hasOwn(labels, origin.kind)) return 'Non renseignée';
  return [origin.roomName, origin.actorName || labels[origin.kind]].filter(Boolean).join(' · ');
}
