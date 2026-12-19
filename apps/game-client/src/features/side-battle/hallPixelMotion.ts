import type { BattlePose } from './battle';

// Each character has its own WebP. The glob resolves URLs without fetching a
// texture until its owner is on the stage.
const urls = import.meta.glob<string>('../../assets/hall-pixel/*.webp', { eager: true, import: 'default', query: '?url' });
export function hallSheet(name: string): string | undefined {
  return urls[`../../assets/hall-pixel/${name}.webp`];
}

// Pixels from top of neutral pose to sole. All 16 cells share the same scale.
const heights = new Map<string, number>([
  ['copiste-aveugle', 104], ['page-inachevee', 104], ['echo-politesse', 104],
  ['porteur', 102], ['mina', 106], ['thomas', 112], ['mane-canon', 105],
  ['sentinelle-seuil', 106], ['veilleur-tapis', 107], ['veilleur-lanterne', 104],
  ['himlit', 104], ['majordome', 104], ['porteur-plateau', 104],
]);
export function hallCombatSheet(figure: string) {
  const height = heights.get(figure);
  const url = hallSheet(figure);
  return height && url ? { url, height } : undefined;
}

const idleCycles = {
  breath: [0,0,1,2,2,1,0,0,0,3,0,0],
  reading: [0,0,1,1,2,2,2,1,0,0],
  floating: [0,1,2,3,2,1],
  heavy: [0,1,2,1,0,3],
};

export function hallIdle(figure: string, seconds: number) {
  const floating = figure === 'echo-politesse' || figure === 'page-inachevee' || figure.startsWith('veilleur-') || figure === 'porteur-plateau';
  const heavy = figure === 'sentinelle-seuil';
  const reading = figure === 'thomas';
  const frames = floating ? idleCycles.floating : heavy ? idleCycles.heavy : reading ? idleCycles.reading : idleCycles.breath;
  const period = figure === 'page-inachevee' ? 1.12 : floating ? 1.8 : heavy ? 2.8 : reading ? 3.4 : figure === 'mina' ? 2.1 : 2.55;
  return frames[Math.floor(seconds / period * frames.length) % frames.length]!;
}

// motionCueProgress maps each authored contact (even rapid attacks) to .54.
// The hit clock is separate so delayed, reflected and multi-target impacts
// never run on the caster's wind-up.
export function hallCombatFrame(figure: string, seconds: number, cue: BattlePose | undefined, progress: number, sinceHitMs: number) {
  if (sinceHitMs >= 0 && sinceHitMs < 350)
    return sinceHitMs < 42 ? 12 : sinceHitMs < 145 ? 13 : sinceHitMs < 245 ? 14 : 15;
  if (!cue || cue.action === 'interrupt' || cue.action === 'pass' || cue.action === 'move' || progress >= 1)
    return hallIdle(figure, seconds);
  if (cue.motion === 'guard') return progress < .24 || progress > .8 ? 4 : 12;
  if (cue.motion === 'butler-bow') return progress < .24 ? 4 : progress < .72 ? 5 : 11;
  if (progress < .28) return progress < .14 ? 4 : 5;
  if (progress < .54) return progress < .38 ? 6 : progress < .47 ? 7 : 8;
  return progress < .68 ? 9 : progress < .8 ? 10 : progress < .94 ? 11 : 0;
}
