import type { Fighter } from './battle';

export const hallHimlitKey = 'canon.enemy.himlit.weakened';
export const hallHimlitRewriteLabel = 'Réécriture infinie';
export const hallHimlitAnalysisLine = 'Je suis au delà de votre compréhension';
export const hallHimlitClosingLine = 'PLACEHOLDER';
export const rewriteCrossMs = 810;

export type HimlitDuelPose = { phase: 'levitate' | 'cross'; startedAt?: number };

export function himlitDuelPosition(fighter: Fighter, homeX: number, homeZ: number, now?: number) {
  const cue = fighter.himlitDuelPose;
  if (!cue) return { x: homeX, z: homeZ, lift: 0 };
  const time = cue.startedAt != null && now != null ? Math.max(0, now - cue.startedAt) : null;
  const smooth = (fraction: number) => {
    const t = Math.min(1, fraction);
    return t * t * (3 - 2 * t);
  };
  if (cue.phase === 'levitate')
    return { x: homeX, z: homeZ, lift: 1.65 * (time == null ? 1 : smooth(time / 680)) };
  const progress = time == null ? 1 : smooth(time / rewriteCrossMs);
  // Aim for the gap between the four party slots in the middle rank.
  return { x: homeX + (-6.1 - homeX) * progress, z: homeZ + (.0 - homeZ) * progress,
    lift: 1.65 * (1 - progress) + Math.sin(progress * Math.PI) * .55 };
}
