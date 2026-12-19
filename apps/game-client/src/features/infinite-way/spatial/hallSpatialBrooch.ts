export type HallBroochPlace = 'servant' | 'console';
export type HallBroochStage = 'unoffered' | 'looking' | 'found' | 'returned' | 'declined';
export type HallBroochAction = 'accept' | 'decline' | 'take' | 'return';

export const HALL_BROOCH_TALK_RADIUS = 1.25;
export const HALL_BROOCH_TAKE_RADIUS = .75;

export function isHallBroochStage(value: unknown): value is HallBroochStage {
  return value === 'unoffered' || value === 'looking' || value === 'found' || value === 'returned' || value === 'declined';
}

/** The local demo retains only what was done on this screen. The connected
 * client uses these transitions to present choices, never to grant them. */
export function hallBroochNext(stage: HallBroochStage, place: HallBroochPlace, action: HallBroochAction): HallBroochStage | undefined {
  if (place === 'console') return action === 'take' && stage === 'looking' ? 'found' : undefined;
  if (stage === 'unoffered') {
    if (action === 'accept') return 'looking';
    if (action === 'decline') return 'declined';
  }
  if (stage === 'found' && action === 'return') return 'returned';
  return undefined;
}
