import { gameEngineApi } from '../../../shared/api/gameEngineApi';

export type TraversalAvailability = { enabled: boolean; message: string | null; developerTrainingEnabled?: boolean; hallCombatLoop?: boolean };

export function getTraversalAvailability(): Promise<TraversalAvailability> {
  return gameEngineApi.get<TraversalAvailability>('/api/v2/traversal-availability');
}
