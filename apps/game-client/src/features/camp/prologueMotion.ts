import { computed, ref, type Ref } from 'vue';
import { boundedPaintedParallax } from '../infinite-way/spatial/paintedDepthMotion';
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

  const framing = computed(() => {
    const s = scale.value;
    const pan = (n: number) => 100 * Math.min(0, Math.max(1 - s, .5 - s * n));
    const {x,y} = player.value;
    return {s, x:pan(x / width), y:pan(y / height)};
  });
  const style = computed(() => {
    const {s,x,y} = framing.value;
    return { transform: `translate(${x}%,${y}%) scale(${s})` };
  });
  const followBlend = computed(() => (scale.value-1)/(followScale-1));
  const atmosphere = computed(() => {
    const {s,x,y} = framing.value;
    const midpoint = 50 * (1-s);
    return boundedPaintedParallax(
      {x:(midpoint-x)/s, z:(midpoint-y)/s}, {x:.19,z:.12,maxX:2.1,maxZ:1.25},
      followBlend.value, !reduced.matches,
    );
  });

  return {follow,style,toggle,advance,atmosphere,followBlend,framing};
}

export function walkFacing(dx: number, dy: number) {
  return { row: rows[Math.round(Math.atan2(Math.abs(dx), dy) * 4 / Math.PI)]!, flip: dx < 0 };
}
