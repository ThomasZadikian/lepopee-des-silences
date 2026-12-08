import { gameEngineApi } from '../../../shared/api/gameEngineApi';

export type TraversalAvailability = { enabled: boolean; message: string | null };

export function getTraversalAvailability(): Promise<TraversalAvailability> {
  return gameEngineApi.get<TraversalAvailability>('/api/v2/traversal-availability');
}
