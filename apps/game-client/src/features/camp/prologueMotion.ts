import { computed, ref, type Ref } from 'vue';
import type { Point } from './camp';

const followScale = 1.48;
const zoomDurationMs = 320;
const rows = [0, 1, 2, 4, 3] as const;

export function usePrologueCamera(player: Readonly<Ref<Point>>, width: number, height: number, reduced: Pick<MediaQueryList, 'matches'>) {
  const follow = ref(false);
  const scale = ref(1);
  let zoom: { from: number; to: number; start: number } | undefined;

  function advance(now: number) {
    if (!zoom) return;
    const t = Math.min(1, Math.max(0, (now - zoom.start) / zoomDurationMs));
    // Ease only the zoom. Following a moving world position is not a transition
    // and must not restart a CSS animation on every frame.
    scale.value = reduced.matches ? zoom.to : zoom.from + (zoom.to - zoom.from) * (t * t * (3 - 2 * t));
    if (reduced.matches || t === 1) zoom = undefined;
  }

  function toggle(now = performance.now()) {
    advance(now);
    follow.value = !follow.value;
    const target = follow.value ? followScale : 1;
    zoom = { from: scale.value, to: target, start: now };
    advance(now);
  }

  const style = computed(() => {
    const s = scale.value;
    const pan = (n: number) => 100 * Math.min(0, Math.max(1 - s, .5 - s * n));
    const {x,y} = player.value;
    return { transform: `translate(${pan(x / width)}%,${pan(y / height)}%) scale(${s})` };
  });

  return {follow,style,toggle,advance};
}

export function walkFacing(dx: number, dy: number) {
  return { row: rows[Math.round(Math.atan2(Math.abs(dx), dy) * 4 / Math.PI)]!, flip: dx < 0 };
}
