import type { Fighter } from './battle';

export const targetHaloColors = { ally: '#79f2a5', enemy: '#ff737d' } as const;
export type TargetHaloSide = Fighter['side'];
export type TargetHalo = { id: string; side: TargetHaloSide };
export const targetHaloPeriodMs = 1400;

// Keep the outline present between pulses. At rest it is fully visible.
export const targetHaloStrength = (elapsed: number) =>
  .58 + .42 * (.5 + .5 * Math.cos(elapsed * 2 * Math.PI / targetHaloPeriodMs));
