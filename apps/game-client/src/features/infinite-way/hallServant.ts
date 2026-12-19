export const HALL_SERVANT_PROFILE = 'event.hall.cracked-tray';
export const HALL_SERVANT_LOOP = 4.8;
export const HALL_SERVANT_REPORT_ARRIVAL_MS = 1450;
export const HALL_SERVANT_REPORT_VANISH_MS = 900;
export type HallServantReportStage = 'arrival' | 'exchange' | 'vanish' | 'done';

type Marker = { rewardProfile: string; state: string; parentNodeIds: readonly string[] };
export type HallServantCue = 'offstage' | 'still' | 'loop' | 'dialogue' | HallServantReportStage;

export function hallServantCue(node: Marker | undefined, current: string, reachable: boolean,
  blocked: boolean, motion: boolean): HallServantCue {
  if (node?.rewardProfile !== HALL_SERVANT_PROFILE || node.state === 'Resolved') return 'offstage';
  if (!reachable) return 'offstage';
  return !blocked && motion && node.parentNodeIds.includes(current) ? 'loop' : 'still';
}

export function hallServantFrame(elapsed: number): { pose: 0 | 1 | 2; fall: number | null } {
  const phase = Math.max(elapsed, 0) % HALL_SERVANT_LOOP;
  if (phase < .72) return { pose: 0, fall: null };
  if (phase < 1.15) return { pose: 0, fall: (phase - .72) / .43 };
  if (phase < 2.45) return { pose: 1, fall: 1 };
  if (phase < 3.4) return { pose: 2, fall: null };
  return { pose: 0, fall: null };
}
