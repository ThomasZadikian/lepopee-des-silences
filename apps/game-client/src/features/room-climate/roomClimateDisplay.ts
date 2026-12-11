import type { RoomClimateStateDto } from '../runs/types/runTypes';

export type RoomClimateDisplay = {
  key: string | null;
  type: string | null;
  displayName: string;
  description: string | null;
  source: string | null;
  duration: string;
  roomId: string | null;
};

const TYPE_LABELS = {
  Grey: {
    displayName: 'Grisaille',
    description: 'La puissance de base des techniques ennemies diminue de 10 %.',
  },
  Rain: {
    displayName: 'Pluie',
    description: 'Chaque allié commence le combat avec 5 points de garde supplémentaires.',
  },
  Heatwave: {
    displayName: 'Canicule',
    description: 'La puissance de base des techniques ennemies augmente de 10 %.',
  },
  Hail: {
    displayName: 'Grêle',
    description: 'La grêle anime la salle, sans modifier les règles du combat.',
  },
  Accalmie: {
    displayName: 'Accalmie',
    description: 'L’Accalmie ne modifie aucune statistique de combat.',
  },
  Brume: {
    displayName: 'Brume',
    description: 'Le Focus de tous les combattants est réduit de 25 %.',
  },
  Orage: {
    displayName: 'Orage',
    description: 'Les techniques magiques des deux camps infligent 15 % de dégâts supplémentaires.',
  },
  PluieDeCendres: {
    displayName: 'Pluie de cendres',
    description: 'Les techniques de feu infligent 25 % de dégâts supplémentaires et les soins produits diminuent de 25 %, dans les deux camps.',
  },
  PluieViolacee: {
    displayName: 'Pluie violacée',
    description: 'Les nouveaux effets de dégâts périodiques infligent 25 % de dégâts supplémentaires, dans les deux camps.',
  },
} satisfies Record<string, { displayName: string; description: string }>;

export type RoomWeatherType = keyof typeof TYPE_LABELS;
export const roomWeatherTypes = Object.keys(TYPE_LABELS) as RoomWeatherType[];
function labelsFor(type: string) {
  return Object.hasOwn(TYPE_LABELS, type) ? TYPE_LABELS[type as RoomWeatherType] : undefined;
}

export function resolveRoomClimateDisplay(
  climate: RoomClimateStateDto | null | undefined,
): RoomClimateDisplay | null {
  if (!climate) return null;

  if (typeof climate === 'string') {
    const fallback = labelsFor(climate);
    return {
      key: climate,
      type: climate,
      displayName: fallback?.displayName ?? climate,
      description: fallback?.description ?? null,
      source: null,
      duration: 'Salle actuelle uniquement',
      roomId: null,
    };
  }

  const type = climate.type ?? climate.key ?? null;
  const fallback = type ? labelsFor(type) : undefined;

  return {
    key: climate.key ?? null,
    type,
    displayName: climate.displayName ?? fallback?.displayName ?? type ?? 'Climat actif',
    description: climate.description ?? fallback?.description ?? null,
    source: climate.source ?? null,
    duration: climate.expiresWhen ?? climate.expiresAt ?? 'Salle actuelle uniquement',
    roomId: climate.roomId ?? null,
  };
}
