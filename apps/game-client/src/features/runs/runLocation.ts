import type { RunDto } from './types/runTypes';

type RunLocation = Pick<RunDto, 'id' | 'explorationMode'>;

export function isSpatialRun(run: Pick<RunDto, 'explorationMode'> | null | undefined): boolean {
  return run?.explorationMode === 'spatial';
}

/** The server's saved mode selects the UI; links cannot change a traversal's rules. */
export function runLocation(run: RunLocation): string {
  const root = `/run/${encodeURIComponent(run.id)}`;
  return isSpatialRun(run) ? `${root}/hall` : root;
}
