export const PALIER_ARRIVAL_TEXT = "Soudainement, la vie reprit toute sa force dans les veines de nos quatre protagonistes, tandis qu’ils faisaient leurs premiers pas sur le Palier.";

export const palierArrivalMarks = {
  established: 2.3, ink: 6.4, reading: 11.9, arc: 14.6, steps: 19.2, push: 21.5, end: 24,
} as const;

type XYZ = readonly [number, number, number];
const wide: XYZ = [0, 25.5, 37.5], wideAim: XYZ = [0, 1.15, .55];
const page: XYZ = [0, 4.65, -2.35], pageAim: XYZ = [0, 4.04, -7.72];
const facing: XYZ = [0, 2.96, 2.18], partyAim: XYZ = [0, 1.11, 7.72];
const close: XYZ = [0, 2.19, 3.91], closeAim: XYZ = [0, 1.07, 6.6];

function range(value: number, start: number, end: number) {
  return Math.min(1, Math.max(0, (value - start) / (end - start)));
}
const ease = (n: number) => n * n * (3 - 2 * n);
function lerp(from: XYZ, to: XYZ, t: number): XYZ {
  return [from[0] + (to[0] - from[0]) * t, from[1] + (to[1] - from[1]) * t, from[2] + (to[2] - from[2]) * t];
}
function bezier(from: XYZ, a: XYZ, b: XYZ, to: XYZ, t: number): XYZ {
  return lerp(lerp(lerp(from, a, t), lerp(a, b, t), t), lerp(lerp(a, b, t), lerp(b, to, t), t), t);
}

/** Shared timing for the native camera and the illustrated playback. No battle state. */
export function samplePalierArrival(time: number) {
  const { established, ink, reading, arc, steps, push, end } = palierArrivalMarks;
  let position = wide, aim = wideAim;
  if (time < ink) {
    const t = ease(range(time, established, ink));
    position = bezier(wide, [.7, 24.5, 28.5], [.3, 10.1, 4.6], page, t);
    aim = lerp(wideAim, pageAim, ease(t));
  } else if (time < arc) {
    position = page;
    aim = pageAim;
  } else if (time < steps) {
    const t = ease(range(time, arc, steps));
    position = bezier(page, [6.8, 6.65, -2.8], [5.8, 5.2, 1.65], facing, t);
    aim = bezier(pageAim, [-.45, 2.75, -5.3], [0, 1.25, 4.8], partyAim, t);
  } else {
    const walk = ease(range(time, steps, push));
    const t = ease(range(time, push, end));
    position = lerp(facing, close, t);
    aim = lerp(lerp(partyAim, closeAim, walk), closeAim, t);
  }
  return {
    position, aim,
    phase: time < established ? 'room' : time < ink ? 'push' : time < reading ? 'writing'
      : time < arc ? 'reading' : time < steps ? 'travelling' : time < push ? 'heroes' : 'fade',
    letters: Math.floor(PALIER_ARRIVAL_TEXT.length * range(time, ink, reading)),
    walk: ease(range(time, steps, push)),
    aura: ease(range(time, steps - .38, steps + .6)),
    black: Math.max(1 - ease(range(time, 0, .9)), ease(range(time, push + .45, end - .13))),
    complete: time >= end,
  } as const;
}
