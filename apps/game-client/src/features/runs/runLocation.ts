import { PALIER_ROOM_KEY } from '../infinite-way/palierRoomKey';
import type { RunDto } from './types/runTypes';

type RunLocation = Pick<RunDto, 'id' | 'explorationMode'> & { currentRoom?: Pick<RunDto['currentRoom'], 'catalogRoomKey'> | null };

export function isSpatialRun(run: Pick<RunDto, 'explorationMode'> | null | undefined): boolean {
  return run?.explorationMode === 'spatial';
}

/** The server's saved mode selects the UI; links cannot change a traversal's rules. */
export function runLocation(run: RunLocation): string {
  const root = `/run/${encodeURIComponent(run.id)}`;
  if (!isSpatialRun(run)) return root;
  return `${root}/${run.currentRoom?.catalogRoomKey === PALIER_ROOM_KEY ? 'palier' : 'hall'}`;
}
