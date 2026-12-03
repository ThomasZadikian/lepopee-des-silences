type Point = { x: number; y: number };
export type HospitalLight = { warm: number; cool: number; shade: number };
export type WardWindow = Point & { side: 'left' | 'right' };
const key = (x: number, y: number) => `${x},${y}`;
const CASTERS = new Set(['cot', 'windowDrape', 'medicineCabinet', 'IVStand']);
const limit = (v: number, high: number) => Math.min(high, Math.max(0, v));

function transmission(source: Point, tile: Point, blockers: ReadonlySet<string>) {
  const dx = tile.x - source.x, dy = tile.y - source.y;
  const length = Math.max(Math.abs(dx), Math.abs(dy));
  for (let i = 1; i < length; i++) {
    if (blockers.has(key(Math.round(source.x + dx * i / length), Math.round(source.y + dy * i / length))))
      return .24;
  }
  return 1;
}

export function buildHospitalLighting(
  floor: readonly Point[], decor: ReadonlyMap<string, string>, obstacles: ReadonlySet<string>,
  backEdges?: (p: Point) => { left: boolean; right: boolean },
) {
  const cells = new Set(floor.map(({ x, y }) => key(x, y)));
  const blockers = new Set(obstacles);
  for (const [k, p] of decor) if (CASTERS.has(p)) blockers.add(k);

  // The cutaway exposes the front edges. Place windows on the far edge nearest the bay.
  const lamp = floor.find(({ x, y }) => decor.get(key(x, y)) === 'nightstandCandle');
  const focus = lamp ?? floor[Math.floor(floor.length / 2)];
  let window: WardWindow | null = null;
  let windowCost = Infinity;
  for (const p of floor) {
    if (obstacles.has(key(p.x, p.y))) continue;
    const { left, right } = backEdges?.(p) ?? {
      left: !cells.has(key(p.x, p.y - 1)), right: !cells.has(key(p.x - 1, p.y)),
    };
    if (!left && !right) continue;
    const cost = Math.hypot(p.x - focus.x, p.y - focus.y) + (left && right ? 1 : 0);
    if (cost < windowCost) {
      window = { ...p, side: left ? 'left' : 'right' };
      windowCost = cost;
    }
  }

  const tiles = new Map<string, HospitalLight>();
  for (const p of floor) {
    const distCold = window ? Math.hypot(p.x - window.x, p.y - window.y) : Infinity;
    const distWarm = lamp ? Math.hypot(p.x - lamp.x, p.y - lamp.y) : Infinity;
    const coldTransmission = window ? transmission(window, p, blockers) : 1;
    const warmTransmission = lamp ? transmission(lamp, p, blockers) : 1;
    const coldBase = .25 * Math.exp(-distCold * .47);
    const warmBase = .37 * Math.exp(-distWarm * .66);
    const lost = coldBase * (1 - coldTransmission) + warmBase * (1 - warmTransmission);
    const shade = .08 + lost * 2.45 + (blockers.has(key(p.x, p.y)) ? .08 : 0);
    tiles.set(key(p.x, p.y), {
      warm: warmBase * warmTransmission, cool: coldBase * coldTransmission, shade: limit(shade, .37),
    });
  }
  return { window, tiles };
}

/** A room-space light field, shown only on walkable scenery so tactical overlays stay bright. */
export function paintHospitalTile(
  ctx: CanvasRenderingContext2D, light: HospitalLight, x: number, y: number, width: number,
) {
  const half = width / 2;
  const rise = width / 4;
  ctx.save();
  ctx.beginPath();
  ctx.moveTo(x, y - rise);
  ctx.lineTo(x + half, y);
  ctx.lineTo(x, y + rise);
  ctx.lineTo(x - half, y);
  ctx.closePath();
  ctx.clip();
  const paint = (color: string) => {
    ctx.fillStyle = color;
    ctx.fillRect(x - half, y - rise, width, rise * 2);
  };
  paint(`rgba(10,18,24,${light.shade})`);
  if (light.cool > .005) paint(`rgba(158,211,217,${light.cool})`);
  if (light.warm > .005) paint(`rgba(255,199,112,${light.warm})`);
  ctx.restore();
}
