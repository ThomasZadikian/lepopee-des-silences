import { gameEngineApi } from '../../shared/api/gameEngineApi';

export type WayResources = { fragments: number; indices: number; marques: number };
export type WayNode = { id: string; level: number; label: string; kind: string; eventType?: string | null };
export type WayEdge = { from: string; to: string };
export type WayChoice = { id: string; label: string; hint: string };
export type WayEventChoice = { choiceId: string; label: string; consequencePreview: string };
export type WayVisit = {
  nodeId: string;
  pathToken: string;
  title: string; text: string; delta: WayResources;
  event: { eventType: string; title: string; description: string; fragment?: string | null };
};
export type WaySnapshot = {
  seed: number;
  currentNodeId: string;
  isComplete: boolean;
  resources: WayResources;
  nodes: WayNode[];
  edges: WayEdge[];
  choices: WayChoice[];
  visits: WayVisit[];
  pendingEvent?: { nodeId: string; choices: WayEventChoice[] } | null;
};

export function loadInfiniteWay(seed?: number, path: string[] = []) {
  const query = new URLSearchParams();
  if (seed !== undefined) query.set('seed', String(seed));
  if (path.length) query.set('path', path.join(','));
  return gameEngineApi.get<WaySnapshot>(`/api/dev/v2/infinite-way?${query}`);
}
