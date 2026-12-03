import { gameEngineApi } from '../../shared/api/gameEngineApi';
import type { WayChoice, WayEdge, WayEventChoice, WayNode, WayVisit } from './infiniteWayApi';

export type HallSnapshot = {
  seed: number;
  currentNodeId: string;
  isComplete: boolean;
  vitality: number; clues: number; fragments: number; soiledCarpet: boolean;
  nodes: WayNode[];
  edges: WayEdge[];
  choices: WayChoice[];
  visits: WayVisit[];
  pendingEvent?: { nodeId: string; choices: WayEventChoice[] } | null;
};

export function replayHall(seed?: number, path: string[] = []) {
  const params = new URLSearchParams();
  if (seed !== undefined) params.set('seed', String(seed));
  if (path.length) params.set('path', path.join(','));
  return gameEngineApi.get<HallSnapshot>(`/api/dev/v2/infinite-way/hall?${params}`);
}
