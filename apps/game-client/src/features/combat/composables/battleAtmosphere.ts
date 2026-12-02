type FloorDepth = { cool: number; warm: number };

const clamp = (x: number) => Math.min(1, Math.max(0, x));
const smooth = (x: number) => x * x * (3 - 2 * x);

/** A light wash tied to each position in the room, never to the pan/zoom of the camera. */
export function makeBattleAtmosphere(width: number, height: number): (x: number, y: number) => FloorDepth {
  const size = width + height - 2;
  if (size <= 0) return () => ({ cool: 0, warm: 0 });
  const samples = Array.from({ length: size + 1 }, (_, step) => {
    const near = step / size;
    const cool = .33 * smooth(clamp((.78 - near) / .70));
    const warm = .095 * smooth(clamp((near - .35) / .58));
    return { cool, warm };
  });
  return (x, y) => samples[Math.max(0, Math.min(size, x + y))]!;
}

function paintDepthColours(ctx: CanvasRenderingContext2D, depth: FloorDepth, x: number, y: number, width: number, height: number) {
  if (depth.cool >= .004) {
    ctx.fillStyle = `rgba(99,120,165,${depth.cool})`;
    ctx.fillRect(x, y, width, height);
  }
  if (depth.warm >= .004) {
    ctx.fillStyle = `rgba(249,183,112,${depth.warm})`;
    ctx.fillRect(x, y, width, height);
  }
}

/** Paint before the player overlays. This never dims a figure, turn ring, or target preview. */
export function paintBattleDepth(ctx: CanvasRenderingContext2D, depth: FloorDepth, x: number, y: number, width: number) {
  if (depth.cool < .004 && depth.warm < .004) return;
  const half = width / 2, rise = width / 4;
  ctx.save();
  ctx.beginPath();
  ctx.moveTo(x, y - rise);
  ctx.lineTo(x + half, y);
  ctx.lineTo(x, y + rise);
  ctx.lineTo(x - half, y);
  ctx.closePath();
  ctx.clip();
  paintDepthColours(ctx, depth, x - half, y - rise, width, rise * 2);
  ctx.restore();
}

/** Walls and their floor base share one sprite. Tint their existing alpha footprint, never
 * the empty space behind it. Quantize the wash for a small cache per original sprite. */
export function createObstacleMist() {
  const cache = new WeakMap<HTMLCanvasElement, Map<number, HTMLCanvasElement>>();
  return (original: HTMLCanvasElement, depth: FloorDepth): HTMLCanvasElement => {
    const cool = Math.round(depth.cool * 24), warm = Math.round(depth.warm * 24);
    if (!cool && !warm) return original;
    const id = cool * 16 + warm;
    const variants = cache.get(original) ?? new Map<number, HTMLCanvasElement>();
    const hit = variants.get(id);
    if (hit) return hit;
    const canvas = document.createElement('canvas');
    canvas.width = original.width;
    canvas.height = original.height;
    const ctx = canvas.getContext('2d');
    if (!ctx) return original;
    ctx.drawImage(original, 0, 0);
    ctx.globalCompositeOperation = 'source-atop';
    paintDepthColours(ctx, { cool: cool / 24, warm: warm / 24 }, 0, 0, canvas.width, canvas.height);
    variants.set(id, canvas);
    cache.set(original, variants);
    return canvas;
  };
}
