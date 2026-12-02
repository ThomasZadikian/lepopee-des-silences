/** Two cached stride poses. Reuse the idle figure on stop or with reduced motion. */
export function walkingPose(timestamp: number, moving: boolean, reducedMotion: boolean): 0 | 1 | 2 {
  if (!moving || reducedMotion) return 0;
  return Math.floor(timestamp / 115) % 2 === 0 ? 1 : 2;
}
